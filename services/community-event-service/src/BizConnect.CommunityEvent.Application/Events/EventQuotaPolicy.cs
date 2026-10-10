namespace BizConnect.CommunityEvent.Application.Events;

public interface IEventQuotaPolicy { Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct); }
public sealed class EventQuotaExceededException : Exception;

public sealed record EventQuotaUsage(Guid TenantId, string Code, long UsageValue, decimal? LimitValue, DateTimeOffset PeriodStart, DateTimeOffset PeriodEnd);
public sealed record GetEventQuotaUsageQuery(Guid TenantId) : MediatR.IRequest<EventQuotaUsage>;
public sealed class GetEventQuotaUsageHandler(EventAccess access, IEventRepository repository) : MediatR.IRequestHandler<GetEventQuotaUsageQuery, EventQuotaUsage>
{
    public Task<EventQuotaUsage> Handle(GetEventQuotaUsageQuery query, CancellationToken ct)
    { access.Manage(query.TenantId, true); return repository.QuotaUsageAsync(query.TenantId, ct); }
}
