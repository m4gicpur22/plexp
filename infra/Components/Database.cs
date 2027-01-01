using Pulumi;
using Pulumi.AzureNative.Sql;
using Pulumi.AzureNative.Sql.Inputs;
using SqlDatabase = Pulumi.AzureNative.Sql.Database;

namespace Plexp.Infra.Components;

/// <summary>The Azure SQL server and its free-offer database. Sign-in is Entra only.</summary>
public class Database
{
    private readonly Server server;
    private readonly SqlDatabase database;

    public Database(AzureContext azure, string adminGroupId)
    {
        server = new Server("sql", new ServerArgs
        {
            ServerName = azure.NameFor("sql"),
            ResourceGroupName = azure.ResourceGroupName,
            Version = "12.0",
            MinimalTlsVersion = MinimalTlsVersion.MinimalTlsVersion_1_2,
            PublicNetworkAccess = ServerPublicNetworkAccessFlag.Enabled,
            Administrators = new ServerExternalAdministratorArgs
            {
                AdministratorType = AdministratorType.ActiveDirectory,
                AzureADOnlyAuthentication = true,
                PrincipalType = PrincipalType.Group,
                Login = Constants.AdminGroupName,
                Sid = adminGroupId,
                TenantId = azure.TenantId,
            },
        });

        // 0.0.0.0 is Azure's special value for "allow Azure services". It lets the API
        // reach the server; sign-in still requires an Entra identity with access.
        var allowAzureServices = new FirewallRule("sql-allow-azure", new FirewallRuleArgs
        {
            FirewallRuleName = "AllowAllWindowsAzureIps",
            ResourceGroupName = azure.ResourceGroupName,
            ServerName = server.Name,
            StartIpAddress = "0.0.0.0",
            EndIpAddress = "0.0.0.0",
        });

        // If the free monthly allowance runs out, the database pauses until the next
        // month instead of charging.
        database = new SqlDatabase("sql-database", new DatabaseArgs
        {
            DatabaseName = azure.NameFor("sqldb"),
            ResourceGroupName = azure.ResourceGroupName,
            ServerName = server.Name,
            Sku = new SkuArgs
            {
                Name = "GP_S_Gen5",
                Tier = "GeneralPurpose",
                Family = "Gen5",
                Capacity = 2,
            },
            MinCapacity = 0.5,
            AutoPauseDelay = 15, // Minutes. The free offer doesn't allow another value.
            MaxSizeBytes = 32L * 1024 * 1024 * 1024,
            RequestedBackupStorageRedundancy = BackupStorageRedundancy.Local,
            UseFreeLimit = true,
            FreeLimitExhaustionBehavior = FreeLimitExhaustionBehavior.AutoPause,
        });
    }

    /// <summary>A connection string with no password. The client signs in as a managed identity.</summary>
    public Output<string> ConnectionStringFor(Output<string> identityClientId) => Output.Format(
        $"Server=tcp:{server.FullyQualifiedDomainName},1433;Database={database.Name};Authentication=Active Directory Managed Identity;User Id={identityClientId};Encrypt=True;");
}
