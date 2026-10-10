using BizConnect.CommunityEvent.Application.Events;
namespace BizConnect.CommunityEvent.IntegrationTests;
internal sealed class ControlledEventQuota : IEventQuotaPolicy
{
    public decimal? Limit { get; set; }
    public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Limit);
}
