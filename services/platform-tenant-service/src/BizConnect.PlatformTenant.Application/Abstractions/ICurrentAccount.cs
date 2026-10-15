namespace BizConnect.PlatformTenant.Application.Abstractions;

public interface ICurrentAccount
{
    bool IsAuthenticated { get; }

    string? IpAddress => null;

    Guid? AccountId { get; }

    Guid? TenantId { get; }

    IReadOnlyCollection<string> Roles { get; }

    IReadOnlyCollection<string> Permissions { get; }

    bool IsSuperAdmin { get; }

    bool HasPermission(string permission);
}
