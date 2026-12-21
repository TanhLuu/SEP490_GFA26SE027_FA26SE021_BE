using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Commands.AllowanceRelease;

/// <summary>
/// A consumed allowance is released once per idempotency key. Invalid quantities are rejected and releasing without a matching consumption is a no-op.
/// </summary>
[Trait("Scope", "Core")]
public sealed class AllowanceReleaseCommandHandlerTests
{
    private readonly MembershipAllowanceWorld _w = new();

    private Task<AllowanceDecision> Release(AllowanceConsumeInput input) =>
        new AllowanceReleaseCommandHandler(_w.Actions()).Handle(new(input), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ReleasesConsumedQuantityOnce()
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

    [Trait("Type", "A")]
    [Fact]
    public async Task ReleasingZeroQuantityIsRejected()
    {
        _w.Seed();
        await Expect.Failure(() => Release(_w.Input() with { Quantity = 0, IdempotencyKey = "release-0", ConsumptionId = Guid.NewGuid() }), "INVALID_BENEFIT_REQUEST");
    }
}
