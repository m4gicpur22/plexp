using Plexp.Infra.Components;
using Pulumi;
using Pulumi.AzureNative.Authorization;

namespace Plexp.Infra;

/// <summary>
/// Creates every component and connects them. Each class receives what it needs here, so this
/// file shows the whole environment, and the details live in Components.
/// </summary>
public class PlexpStack : Stack
{
    public PlexpStack()
    {
        var settings = new StackSettings();
        var azure = new AzureContext(Deployment.Instance.StackName);
        var roles = new RoleAssigner(azure);

        var budget = new MonthlyBudget(azure, settings.MonthlyBudget, settings.BudgetStartDate, settings.BudgetAlertEmail);
        var monitoring = new Monitoring(azure);
        var database = new Database(azure, settings.AdminGroupId);
        var photos = new PhotoStorage(azure, roles);
        var secrets = new SecretStore(azure, roles);

        var apiIdentity = new ApiIdentity(azure);
        var admins = new Principal(settings.AdminGroupId, PrincipalType.Group);
        secrets.AllowRead("api-reads-secrets", apiIdentity.Principal);
        secrets.AllowManage("admins-manage-secrets", admins);
        photos.AllowReadWrite("api-uses-blobs", apiIdentity.Principal);

        var containers = new ContainerEnvironment(azure, monitoring);
        var api = new ApiApp(azure, containers, apiIdentity, settings.ApiImage, new Dictionary<string, Input<string>>
        {
            // Tells the Azure SDK which managed identity to use.
            ["AZURE_CLIENT_ID"] = apiIdentity.ClientId,
            ["APPLICATIONINSIGHTS_CONNECTION_STRING"] = monitoring.InsightsConnectionString,
            ["ConnectionStrings__Plexp"] = database.ConnectionStringFor(apiIdentity.ClientId),
            ["Storage__BlobEndpoint"] = photos.BlobEndpoint,
            ["KeyVault__Uri"] = secrets.Uri,
        });

        ResourceGroupName = azure.ResourceGroupName;
        ApiUrl = api.Url;
    }

    [Output]
    public Output<string> ResourceGroupName { get; private set; }

    [Output]
    public Output<string> ApiUrl { get; private set; }
}
