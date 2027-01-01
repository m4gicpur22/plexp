using Pulumi;
using Pulumi.AzureNative.KeyVault;
using Pulumi.AzureNative.KeyVault.Inputs;

namespace Plexp.Infra.Components;

/// <summary>The Key Vault that holds the app's secrets.</summary>
public class SecretStore
{
    private readonly RoleAssigner roles;
    private readonly Vault vault;

    public SecretStore(AzureContext azure, RoleAssigner roles)
    {
        this.roles = roles;

        vault = new Vault("key-vault", new VaultArgs
        {
            VaultName = azure.NameFor("kv"),
            ResourceGroupName = azure.ResourceGroupName,
            Properties = new VaultPropertiesArgs
            {
                TenantId = azure.TenantId,
                Sku = new SkuArgs { Family = SkuFamily.A, Name = SkuName.Standard },
                EnableRbacAuthorization = true,
                SoftDeleteRetentionInDays = 7,
            },
        });
    }

    public Output<string> Uri => vault.Properties.Apply(p => p.VaultUri!);

    public void AllowRead(string name, Principal principal) =>
        roles.Assign(name, Constants.RoleIds.KeyVaultSecretsUser, principal, vault.Id);

    public void AllowManage(string name, Principal principal) =>
        roles.Assign(name, Constants.RoleIds.KeyVaultSecretsOfficer, principal, vault.Id);
}
