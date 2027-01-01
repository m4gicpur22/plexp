using Pulumi;
using Pulumi.AzureNative.App;
using Pulumi.AzureNative.App.Inputs;

namespace Plexp.Infra.Components;

/// <summary>The backend container app. It scales to zero when nobody is using it.</summary>
public class ApiApp
{
    /// <param name="settings">Environment variables for the API.</param>
    public ApiApp(
        AzureContext azure,
        ContainerEnvironment environment,
        ApiIdentity identity,
        string image,
        IReadOnlyDictionary<string, Input<string>> settings)
    {
        var app = new ContainerApp("api", new ContainerAppArgs
        {
            ContainerAppName = $"{Constants.ProjectName}-api-{azure.Environment}",
            ResourceGroupName = azure.ResourceGroupName,
            ManagedEnvironmentId = environment.ResourceId,
            WorkloadProfileName = ContainerEnvironment.WorkloadProfile,
            Identity = new ManagedServiceIdentityArgs
            {
                Type = ManagedServiceIdentityType.UserAssigned,
                UserAssignedIdentities = { identity.ResourceId },
            },
            Configuration = new ConfigurationArgs
            {
                ActiveRevisionsMode = ActiveRevisionsMode.Single,
                Ingress = new IngressArgs
                {
                    External = true,
                    TargetPort = Constants.ApiPort,
                    AllowInsecure = false,
                },
            },
            Template = new TemplateArgs
            {
                Scale = new ScaleArgs { MinReplicas = 0, MaxReplicas = 1 },
                Containers =
                {
                    new ContainerArgs
                    {
                        Name = "api",
                        Image = image,
                        Resources = new ContainerResourcesArgs { Cpu = 0.25, Memory = "0.5Gi" },
                        Env = settings
                            .Select(s => new EnvironmentVarArgs { Name = s.Key, Value = s.Value })
                            .ToArray(),
                    },
                },
            },
        });

        Url = app.Configuration.Apply(c => $"https://{c?.Ingress?.Fqdn}");
    }

    public Output<string> Url { get; }
}
