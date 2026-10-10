namespace BizConnect.PlatformTenant.Application.PlatformCatalog;

public sealed record PackageCapability(Guid TenantId, string Code, bool IsEnabled,
    DateTimeOffset EvaluatedAt, DateTimeOffset ValidUntil);
public interface IPackageCapabilityReader
{
    Task<PackageCapability> ReadAsync(Guid tenant, string code, CancellationToken ct);
}
