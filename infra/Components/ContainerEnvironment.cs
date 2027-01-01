using Pulumi;
using Pulumi.AzureNative.App;
using Pulumi.AzureNative.App.Inputs;

namespace Plexp.Infra.Components;

/// <summary>The shared environment that container apps run in. It sends their logs to Log Analytics.</summary>
public class ContainerEnvironment
{
    public const string WorkloadProfile = "Consumption";

    public ContainerEnvironment(AzureContext azure, Monitoring monitoring)
    {
        var environment = new ManagedEnvironment("container-env", new ManagedEnvironmentArgs
        {
            EnvironmentName = azure.NameFor("cae"),
            ResourceGroupName = azure.ResourceGroupName,
            AppLogsConfiguration = new AppLogsConfigurationArgs
            {
                Destination = "log-analytics",
                LogAnalyticsConfiguration = new LogAnalyticsConfigurationArgs
                {
                    CustomerId = monitoring.WorkspaceId,
                    SharedKey = monitoring.WorkspaceKey,
                },
            },
            WorkloadProfiles =
            {
                new WorkloadProfileArgs { Name = WorkloadProfile, WorkloadProfileType = "Consumption" },
            },
        });

        ResourceId = environment.Id;
    }

    public Output<string> ResourceId { get; }
}
