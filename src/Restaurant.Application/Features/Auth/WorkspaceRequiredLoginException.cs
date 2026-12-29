namespace Restaurant.Application.Features.Auth;

public sealed class WorkspaceRequiredLoginException : Exception
{
    public const string ErrorCode = "workspace_required";

    public WorkspaceRequiredLoginException(IReadOnlyList<LoginTenantOptionDto> tenants)
        : base("Elija Consola Hinova o un local para ingresar.")
    {
        Tenants = tenants;
    }

    public IReadOnlyList<LoginTenantOptionDto> Tenants { get; }
}
