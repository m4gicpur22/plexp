using Pulumi;
using Pulumi.AzureNative.Authorization;
using Pulumi.AzureNative.Resources;

namespace Plexp.Infra;

/// <summary>What every component needs to know: the environment, its resource group and the Azure account.</summary>
public class AzureContext
{
    public AzureContext(string environment)
    {
        Environment = environment;

        var client = GetClientConfig.Invoke();
        SubscriptionId = client.Apply(c => c.SubscriptionId);
        TenantId = client.Apply(c => c.TenantId);

        // The location comes from azure-native:location.
        var resourceGroup = new ResourceGroup("rg", new ResourceGroupArgs
        {
            ResourceGroupName = NameFor("rg"),
        });
        ResourceGroupName = resourceGroup.Name;
    }

    public string Environment { get; }

    public Output<string> SubscriptionId { get; }

    public Output<string> TenantId { get; }

    public Output<string> ResourceGroupName { get; }

    /// <summary>Applies the naming pattern [type]-plexp-[environment], or [type]-plexp-[part]-[environment].</summary>
    public string NameFor(string type, string? part = null) =>
        part is null
            ? $"{type}-{Constants.ProjectName}-{Environment}"
            : $"{type}-{Constants.ProjectName}-{part}-{Environment}";
}
