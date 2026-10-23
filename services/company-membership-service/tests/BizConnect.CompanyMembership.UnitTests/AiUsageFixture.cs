using BizConnect.CompanyMembership.Application.Business;
namespace BizConnect.CompanyMembership.UnitTests;

internal sealed class AiUsageFixture(long limit = 10) : IPlatformMembershipQuota
{
    public long Limit { get; set; } = limit;
    public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => Task.FromResult<decimal?>(null);
    public Task<long> AiQuestionsAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Limit);
}
