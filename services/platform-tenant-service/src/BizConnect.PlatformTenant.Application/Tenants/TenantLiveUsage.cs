namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record TenantLiveUsage(Guid TenantId, long ActiveMembers, long ReservedMembers, long ChatQuestionsUsed,
    DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd, DateTimeOffset ObservedAt);
public interface ITenantLiveUsageReader
{
    Task<TenantLiveUsage> ReadAsync(Guid tenant, CancellationToken ct);
    Task<AiAdministration.AiTenantUsage> AnalysesAsync(Guid tenant, CancellationToken ct);
}
