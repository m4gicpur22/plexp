using Pulumi;
using Pulumi.AzureNative.Authorization;
using Pulumi.AzureNative.ManagedIdentity;

namespace Plexp.Infra.Components;

/// <summary>
/// The managed identity the API signs in with, so it needs no passwords. Its SQL access is
/// granted in sql/grant-access.sql.
/// </summary>
public class ApiIdentity
{
    public ApiIdentity(AzureContext azure)
    {
        var identity = new UserAssignedIdentity("api-identity", new UserAssignedIdentityArgs
        {
            ResourceName = azure.NameFor("id", "api"),
            ResourceGroupName = azure.ResourceGroupName,
        });

        ResourceId = identity.Id;
        ClientId = identity.ClientId;
        Principal = new Principal(identity.PrincipalId, PrincipalType.ServicePrincipal);
    }

    public Output<string> ResourceId { get; }

    public Output<string> ClientId { get; }

    public Principal Principal { get; }
}
