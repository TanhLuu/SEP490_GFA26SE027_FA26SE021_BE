using BizConnect.CompanyMembership.Application.Features.Insights;
using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementRenewalOutcomes;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Insights.Queries.ReadEngagementRenewalOutcomes;

public sealed class ReadEngagementRenewalOutcomesQueryHandlerTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(30, 0)]
    public async Task RenewalUsesAPaidContinuingTermInsideTheGraceWindow(int gapDays, int expected)
    {
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var membership = Guid.NewGuid();
        var end = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var term = new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = membership,
            Status = PackageSubscriptionStatus.PAID, StartsAt = end.AddYears(-1), EndsAt = end };
        var next = new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = membership,
            Status = PackageSubscriptionStatus.PAID, StartsAt = end.AddDays(gapDays), EndsAt = end.AddYears(1) };
        var page = await new ReadEngagementRenewalOutcomesQueryHandler(new Reader(new([(term, company)], [term, next], null)))
            .Handle(new(tenant, end.AddYears(-2), end.AddMonths(2)), default);
        var outcome = Assert.Single(page.Items);
        Assert.Equal(expected, outcome.NonRenewal);
        Assert.Equal((tenant, company, membership, term.SubscriptionId),
            (outcome.TenantId, outcome.CompanyId, outcome.MembershipId, outcome.SubscriptionId));
    }

    private sealed class Reader(EngagementRenewalSnapshot snapshot) : IEngagementRenewalReader
    {
        public Task<EngagementRenewalSnapshot> ReadAsync(Guid tenant, DateTimeOffset since, DateTimeOffset asOf,
            Guid? after, int size, CancellationToken ct) => Task.FromResult(snapshot);
    }
}
