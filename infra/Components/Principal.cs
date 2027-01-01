using Pulumi;
using Pulumi.AzureNative.Authorization;

namespace Plexp.Infra.Components;

/// <summary>Someone or something that can be given access: a managed identity or an Entra group.</summary>
public record Principal(Input<string> Id, PrincipalType Type);
