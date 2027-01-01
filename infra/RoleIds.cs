namespace Plexp.Infra;

/// <summary>
/// Azure's fixed IDs for built-in roles. The pipeline may only assign the roles listed in
/// pipeline-role-condition.txt, so add new ones there too.
/// </summary>
public static class RoleIds
{
    public const string KeyVaultSecretsUser = "4633458b-17de-408a-b874-0445c86b69e6";
    public const string KeyVaultSecretsOfficer = "b86a8fe4-44ce-4948-aee5-eccb2c155cd7";
    public const string StorageBlobDataContributor = "ba92f5b4-2d11-453d-a403-e96b0029c9fe";
}
