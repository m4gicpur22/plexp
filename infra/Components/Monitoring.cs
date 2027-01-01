using Pulumi;
using Pulumi.AzureNative.ApplicationInsights;
using Pulumi.AzureNative.OperationalInsights;
using Pulumi.AzureNative.OperationalInsights.Inputs;

namespace Plexp.Infra.Components;

/// <summary>The Log Analytics workspace, and Application Insights on top of it.</summary>
public class Monitoring
{
    public Monitoring(AzureContext azure)
    {
        var workspace = new Workspace("logs", new WorkspaceArgs
        {
            WorkspaceName = azure.NameFor("log"),
            ResourceGroupName = azure.ResourceGroupName,
            Sku = new WorkspaceSkuArgs { Name = WorkspaceSkuNameEnum.PerGB2018 },
            RetentionInDays = 30,
            // Keeps ingestion inside the free 5 GB a month.
            WorkspaceCapping = new WorkspaceCappingArgs { DailyQuotaGb = 0.15 },
        });

        var insights = new Component("insights", new ComponentArgs
        {
            ResourceName = azure.NameFor("appi"),
            ResourceGroupName = azure.ResourceGroupName,
            Kind = "web",
            ApplicationType = ApplicationType.Web,
            IngestionMode = IngestionMode.LogAnalytics,
            WorkspaceResourceId = workspace.Id,
        });

        WorkspaceId = workspace.CustomerId;
        WorkspaceKey = GetSharedKeys.Invoke(new GetSharedKeysInvokeArgs
        {
            ResourceGroupName = azure.ResourceGroupName,
            WorkspaceName = workspace.Name,
        }).Apply(keys => Output.CreateSecret(keys.PrimarySharedKey!));
        InsightsConnectionString = insights.ConnectionString;
    }

    public Output<string> WorkspaceId { get; }

    public Output<string> WorkspaceKey { get; }

    public Output<string> InsightsConnectionString { get; }
}
