using Pulumi;
using Pulumi.AzureNative.Authorization;
using Pulumi.AzureNative.Consumption;
using Pulumi.AzureNative.Consumption.Inputs;
using Pulumi.AzureNative.Resources;
using App = Pulumi.AzureNative.App;
using Insights = Pulumi.AzureNative.ApplicationInsights;
using Identity = Pulumi.AzureNative.ManagedIdentity;
using KeyVault = Pulumi.AzureNative.KeyVault;
using Logs = Pulumi.AzureNative.OperationalInsights;
using Sql = Pulumi.AzureNative.Sql;
using Storage = Pulumi.AzureNative.Storage;

namespace Plexp.Infra;

public class PlexpStack : Stack
{
    // Azure's fixed IDs for built-in roles. The pipeline may only assign the roles
    // listed in infra/pipeline-role-condition.txt, so add new ones there too.
    private const string KeyVaultSecretsUser = "4633458b-17de-408a-b874-0445c86b69e6";
    private const string KeyVaultSecretsOfficer = "b86a8fe4-44ce-4948-aee5-eccb2c155cd7";
    private const string StorageBlobDataContributor = "ba92f5b4-2d11-453d-a403-e96b0029c9fe";

    [Output]
    public Output<string> ResourceGroupName { get; private set; }

    [Output]
    public Output<string> ApiUrl { get; private set; }

    public PlexpStack()
    {
        var config = new Config();
        var env = Pulumi.Deployment.Instance.StackName;

        // Naming pattern: <type>-plexp-<env>. The location comes from azure-native:location.
        var resourceGroup = new ResourceGroup("rg", new ResourceGroupArgs
        {
            ResourceGroupName = $"rg-plexp-{env}",
        });

        // The budget covers the whole subscription, not just this resource group, so it
        // also catches anything created elsewhere by accident. It only sends email; it
        // does not stop resources.
        var client = GetClientConfig.Invoke();
        var subscriptionId = client.Apply(c => c.SubscriptionId);
        var tenantId = client.Apply(c => c.TenantId);

        // Set with --secret, because the repo is public.
        var alertEmail = config.RequireSecret("budgetAlertEmail");

        NotificationArgs Alert(ThresholdType type, double percent) => new()
        {
            Enabled = true,
            Operator = OperatorType.GreaterThanOrEqualTo,
            Threshold = percent,
            ThresholdType = type,
            ContactEmails = { alertEmail },
        };

        var monthlyBudget = new Budget("budget", new BudgetArgs
        {
            BudgetName = $"budget-plexp-{env}",
            Scope = Output.Format($"/subscriptions/{subscriptionId}"),
            Category = CategoryType.Cost,
            Amount = config.RequireDouble("monthlyBudget"),
            TimeGrain = TimeGrainType.Monthly,
            TimePeriod = new BudgetTimePeriodArgs
            {
                StartDate = $"{config.Require("budgetStartDate")}T00:00:00Z",
            },
            Notifications =
            {
                ["actual-50"] = Alert(ThresholdType.Actual, 50),
                ["actual-100"] = Alert(ThresholdType.Actual, 100),
                ["forecast-100"] = Alert(ThresholdType.Forecasted, 100),
            },
        });

        // ----- Logs and monitoring -----

        var logWorkspace = new Logs.Workspace("logs", new Logs.WorkspaceArgs
        {
            WorkspaceName = $"log-plexp-{env}",
            ResourceGroupName = resourceGroup.Name,
            Sku = new Logs.Inputs.WorkspaceSkuArgs { Name = Logs.WorkspaceSkuNameEnum.PerGB2018 },
            RetentionInDays = 30,
            // Keeps ingestion inside the free 5 GB a month.
            WorkspaceCapping = new Logs.Inputs.WorkspaceCappingArgs { DailyQuotaGb = 0.15 },
        });

        var appInsights = new Insights.Component("insights", new Insights.ComponentArgs
        {
            ResourceName = $"appi-plexp-{env}",
            ResourceGroupName = resourceGroup.Name,
            Kind = "web",
            ApplicationType = Insights.ApplicationType.Web,
            IngestionMode = Insights.IngestionMode.LogAnalytics,
            WorkspaceResourceId = logWorkspace.Id,
        });

        // ----- API identity -----

        // The API signs in to SQL, storage and Key Vault as this identity, so it needs
        // no passwords. Its SQL access is granted in infra/sql/grant-access.sql.
        var apiIdentity = new Identity.UserAssignedIdentity("api-identity", new Identity.UserAssignedIdentityArgs
        {
            ResourceName = $"id-plexp-api-{env}",
            ResourceGroupName = resourceGroup.Name,
        });

        // ----- SQL -----

        // Object ID of the plexp-admin Entra group. See infra/README.md.
        var adminGroupId = config.Require("adminGroupId");

        var sqlServer = new Sql.Server("sql", new Sql.ServerArgs
        {
            ServerName = $"sql-plexp-{env}",
            ResourceGroupName = resourceGroup.Name,
            Version = "12.0",
            MinimalTlsVersion = Sql.MinimalTlsVersion.MinimalTlsVersion_1_2,
            PublicNetworkAccess = Sql.ServerPublicNetworkAccessFlag.Enabled,
            Administrators = new Sql.Inputs.ServerExternalAdministratorArgs
            {
                AdministratorType = Sql.AdministratorType.ActiveDirectory,
                AzureADOnlyAuthentication = true,
                PrincipalType = Sql.PrincipalType.Group,
                Login = "plexp-admin",
                Sid = adminGroupId,
                TenantId = tenantId,
            },
        });

        // 0.0.0.0 is Azure's special value for "allow Azure services". It lets the API
        // reach the server; sign-in still requires an Entra identity with access.
        var allowAzureServices = new Sql.FirewallRule("sql-allow-azure", new Sql.FirewallRuleArgs
        {
            FirewallRuleName = "AllowAllWindowsAzureIps",
            ResourceGroupName = resourceGroup.Name,
            ServerName = sqlServer.Name,
            StartIpAddress = "0.0.0.0",
            EndIpAddress = "0.0.0.0",
        });

        // Free offer: if the monthly allowance runs out, the database pauses until the
        // next month instead of charging.
        var sqlDatabase = new Sql.Database("sql-database", new Sql.DatabaseArgs
        {
            DatabaseName = $"sqldb-plexp-{env}",
            ResourceGroupName = resourceGroup.Name,
            ServerName = sqlServer.Name,
            Sku = new Sql.Inputs.SkuArgs
            {
                Name = "GP_S_Gen5",
                Tier = "GeneralPurpose",
                Family = "Gen5",
                Capacity = 2,
            },
            MinCapacity = 0.5,
            AutoPauseDelay = 15, // Minutes. The free offer doesn't allow another value.
            MaxSizeBytes = 32L * 1024 * 1024 * 1024,
            RequestedBackupStorageRedundancy = Sql.BackupStorageRedundancy.Local,
            UseFreeLimit = true,
            FreeLimitExhaustionBehavior = Sql.FreeLimitExhaustionBehavior.AutoPause,
        });

        // ----- Storage -----

        var storageAccount = new Storage.StorageAccount("storage", new Storage.StorageAccountArgs
        {
            AccountName = $"stplexp{env}",
            ResourceGroupName = resourceGroup.Name,
            Kind = Storage.Kind.StorageV2,
            Sku = new Storage.Inputs.SkuArgs { Name = Storage.SkuName.Standard_LRS },
            MinimumTlsVersion = Storage.MinimumTlsVersion.TLS1_2,
            EnableHttpsTrafficOnly = true,
            AllowBlobPublicAccess = false,
            AllowSharedKeyAccess = false, // Entra sign-in only
        });

        var photosContainer = new Storage.BlobContainer("photos", new Storage.BlobContainerArgs
        {
            ContainerName = "photos",
            ResourceGroupName = resourceGroup.Name,
            AccountName = storageAccount.Name,
            PublicAccess = Storage.PublicAccess.None,
        });

        // ----- Key Vault -----

        var keyVault = new KeyVault.Vault("key-vault", new KeyVault.VaultArgs
        {
            VaultName = $"kv-plexp-{env}",
            ResourceGroupName = resourceGroup.Name,
            Properties = new KeyVault.Inputs.VaultPropertiesArgs
            {
                TenantId = tenantId,
                Sku = new KeyVault.Inputs.SkuArgs
                {
                    Family = KeyVault.SkuFamily.A,
                    Name = KeyVault.SkuName.Standard,
                },
                EnableRbacAuthorization = true,
                SoftDeleteRetentionInDays = 7,
            },
        });

        // ----- Access -----

        RoleAssignment Grant(string name, Input<string> scope, string roleId, Input<string> principalId, PrincipalType type) =>
            new(name, new RoleAssignmentArgs
            {
                Scope = scope,
                RoleDefinitionId = Output.Format($"/subscriptions/{subscriptionId}/providers/Microsoft.Authorization/roleDefinitions/{roleId}"),
                PrincipalId = principalId,
                PrincipalType = type,
            });

        Grant("api-reads-secrets", keyVault.Id, KeyVaultSecretsUser, apiIdentity.PrincipalId, PrincipalType.ServicePrincipal);
        Grant("api-uses-blobs", storageAccount.Id, StorageBlobDataContributor, apiIdentity.PrincipalId, PrincipalType.ServicePrincipal);
        Grant("admins-manage-secrets", keyVault.Id, KeyVaultSecretsOfficer, adminGroupId, PrincipalType.Group);

        // ----- API container app -----

        var logWorkspaceKey = Logs.GetSharedKeys.Invoke(new Logs.GetSharedKeysInvokeArgs
        {
            ResourceGroupName = resourceGroup.Name,
            WorkspaceName = logWorkspace.Name,
        }).Apply(keys => Output.CreateSecret(keys.PrimarySharedKey!));

        var containerEnvironment = new App.ManagedEnvironment("container-env", new App.ManagedEnvironmentArgs
        {
            EnvironmentName = $"cae-plexp-{env}",
            ResourceGroupName = resourceGroup.Name,
            AppLogsConfiguration = new App.Inputs.AppLogsConfigurationArgs
            {
                Destination = "log-analytics",
                LogAnalyticsConfiguration = new App.Inputs.LogAnalyticsConfigurationArgs
                {
                    CustomerId = logWorkspace.CustomerId,
                    SharedKey = logWorkspaceKey,
                },
            },
            WorkloadProfiles =
            {
                new App.Inputs.WorkloadProfileArgs { Name = "Consumption", WorkloadProfileType = "Consumption" },
            },
        });

        static App.Inputs.EnvironmentVarArgs Setting(string name, Input<string> value) => new() { Name = name, Value = value };

        var apiApp = new App.ContainerApp("api", new App.ContainerAppArgs
        {
            ContainerAppName = $"plexp-api-{env}",
            ResourceGroupName = resourceGroup.Name,
            ManagedEnvironmentId = containerEnvironment.Id,
            WorkloadProfileName = "Consumption",
            Identity = new App.Inputs.ManagedServiceIdentityArgs
            {
                Type = App.ManagedServiceIdentityType.UserAssigned,
                UserAssignedIdentities = { apiIdentity.Id },
            },
            Configuration = new App.Inputs.ConfigurationArgs
            {
                ActiveRevisionsMode = App.ActiveRevisionsMode.Single,
                Ingress = new App.Inputs.IngressArgs
                {
                    External = true,
                    TargetPort = 8080,
                    AllowInsecure = false,
                },
            },
            Template = new App.Inputs.TemplateArgs
            {
                Scale = new App.Inputs.ScaleArgs { MinReplicas = 0, MaxReplicas = 1 },
                Containers =
                {
                    new App.Inputs.ContainerArgs
                    {
                        Name = "api",
                        Image = config.Require("apiImage"),
                        Resources = new App.Inputs.ContainerResourcesArgs { Cpu = 0.25, Memory = "0.5Gi" },
                        Env =
                        {
                            // Tells the Azure SDK which managed identity to use.
                            Setting("AZURE_CLIENT_ID", apiIdentity.ClientId),
                            Setting("APPLICATIONINSIGHTS_CONNECTION_STRING", appInsights.ConnectionString),
                            Setting("ConnectionStrings__Plexp", Output.Format(
                                $"Server=tcp:{sqlServer.FullyQualifiedDomainName},1433;Database={sqlDatabase.Name};Authentication=Active Directory Managed Identity;User Id={apiIdentity.ClientId};Encrypt=True;")),
                            Setting("Storage__BlobEndpoint", storageAccount.PrimaryEndpoints.Apply(e => e.Blob)),
                            Setting("KeyVault__Uri", keyVault.Properties.Apply(p => p.VaultUri!)),
                        },
                    },
                },
            },
        });

        ResourceGroupName = resourceGroup.Name;
        ApiUrl = apiApp.Configuration.Apply(c => $"https://{c?.Ingress?.Fqdn}");
    }
}
