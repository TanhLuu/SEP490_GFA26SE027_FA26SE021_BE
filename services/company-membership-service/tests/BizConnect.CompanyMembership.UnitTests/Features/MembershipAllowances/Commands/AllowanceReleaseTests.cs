using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Commands;

// FN-028-01 Purchase, renew, change package immediately or apply a prepaid term
public sealed class AllowanceReleaseTests
{
    private readonly MembershipAllowanceWorld _w = new();

    private Task<AllowanceDecision> Release(AllowanceConsumeInput input) =>
        new AllowanceReleaseCommandHandler(_w.Actions()).Handle(new(input), default);

    [Fact, UnitCase("FN-028-01", "UTCID07", "N", Pre = "One consumed unit", Input = "Same compensation twice",
        Return = "One negative ledger row; no double release", Exception = "None")]
    public async Task FN028_01_UTCID07_ReleasesConsumedQuantityOnce()
    {
        _w.Seed();
        var input = _w.Input();

        var charge = await _w.Actions().AllowanceConsumeAsync(input, default);
        var result = await Release(input with { IdempotencyKey = "release-1", ConsumptionId = charge.ConsumptionId });
        await Release(input with { IdempotencyKey = "release-1", ConsumptionId = charge.ConsumptionId });

        Assert.Equal(0, result.Used);
        Assert.Equal(0, _w.Store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Equal(2, _w.Store.Rows<MembershipAllowanceUsage>().Count());
        Assert.Equal(2, _w.Store.Saves);
    }
}
