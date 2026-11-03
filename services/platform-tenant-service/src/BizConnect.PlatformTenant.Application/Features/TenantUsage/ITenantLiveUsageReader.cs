using BizConnect.PlatformTenant.Application.Features.AiAdministration;

namespace BizConnect.PlatformTenant.Application.Features.TenantUsage;
public interface ITenantLiveUsageReader
{
    Task<TenantLiveUsage> ReadAsync(Guid tenant, CancellationToken ct);
    Task<AiTenantUsage> AnalysesAsync(Guid tenant, CancellationToken ct);
}
