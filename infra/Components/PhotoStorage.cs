using Pulumi;
using Pulumi.AzureNative.Storage;
using Pulumi.AzureNative.Storage.Inputs;

namespace Plexp.Infra.Components;

/// <summary>The storage account and its private container for food and label photos.</summary>
public class PhotoStorage
{
    private readonly RoleAssigner roles;
    private readonly StorageAccount account;

    public PhotoStorage(AzureContext azure, RoleAssigner roles)
    {
        this.roles = roles;

        account = new StorageAccount("storage", new StorageAccountArgs
        {
            // Storage account names can't contain hyphens.
            AccountName = azure.NameFor("st").Replace("-", ""),
            ResourceGroupName = azure.ResourceGroupName,
            Kind = Kind.StorageV2,
            Sku = new SkuArgs { Name = SkuName.Standard_LRS },
            MinimumTlsVersion = MinimumTlsVersion.TLS1_2,
            EnableHttpsTrafficOnly = true,
            AllowBlobPublicAccess = false,
            AllowSharedKeyAccess = false, // Entra sign-in only
        });

        var photos = new BlobContainer("photos", new BlobContainerArgs
        {
            ContainerName = "photos",
            ResourceGroupName = azure.ResourceGroupName,
            AccountName = account.Name,
            PublicAccess = PublicAccess.None,
        });
    }

    public Output<string> BlobEndpoint => account.PrimaryEndpoints.Apply(e => e.Blob);

    public void AllowReadWrite(string name, Principal principal) =>
        roles.Assign(name, Constants.RoleIds.StorageBlobDataContributor, principal, account.Id);
}
