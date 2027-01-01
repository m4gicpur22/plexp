using Pulumi;
using Pulumi.AzureNative.Authorization;

namespace Plexp.Infra.Components;

/// <summary>Someone or something that can be given access: a managed identity or an Entra group.</summary>
public record Principal(Input<string> Id, PrincipalType Type);

/// <summary>Gives a principal an Azure role on one resource.</summary>
public class RoleAssigner(AzureContext azure)
{
    public void Assign(string name, string roleId, Principal principal, Input<string> resourceId)
    {
        var assignment = new RoleAssignment(name, new RoleAssignmentArgs
        {
            Scope = resourceId,
            RoleDefinitionId = Output.Format(
                $"/subscriptions/{azure.SubscriptionId}/providers/Microsoft.Authorization/roleDefinitions/{roleId}"),
            PrincipalId = principal.Id,
            PrincipalType = principal.Type,
        });
    }
}
