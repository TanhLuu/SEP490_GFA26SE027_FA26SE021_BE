using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Commands;

// FN-028-01 Purchase, renew, change package immediately or apply a prepaid term
public sealed class AllowanceConsumeTests
{
    private readonly MembershipAllowanceWorld _w = new();

    private Task<AllowanceDecision> Consume(AllowanceConsumeInput? input = null) =>
        new AllowanceConsumeCommandHandler(_w.Actions()).Handle(new(input ?? _w.Input()), default);

    [Fact, UnitCase("FN-028-01", "UTCID05", "N", Pre = "Active package allows 5 uses", Input = "Consume 1 allowance, then replay the same request",
        Return = "Allowed; used 1, remaining 4; replay is Duplicate and not charged again", Exception = "None")]
    public async Task FN028_01_UTCID05_ConsumesPurchasedAllowanceExactlyOnce()
    {
        _w.Seed();

        var result = await Consume();

        Assert.Equal((true, 5L, 1L, 4L), (result.Allowed, result.Limit, result.Used, result.Remaining));
        Assert.NotNull(result.ConsumptionId);
        Assert.Equal(1, Assert.Single(_w.Store.Rows<MembershipAllowanceUsage>()).Quantity);
        Assert.Equal(1, _w.Store.Saves);

        var replay = await Consume();

        Assert.True(replay.Duplicate);
        Assert.Equal(1, replay.Used);
        Assert.Single(_w.Store.Rows<MembershipAllowanceUsage>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-028-01", "UTCID27", "B", Pre = "Purchased connection limit 5", Input = "Quantity 6",
        Return = "Denial snapshot stored without charge", Exception = "None")]
    public async Task FN028_01_UTCID27_OverLimitDecisionDoesNotChargeUsage()
    {
        _w.Seed();

        var result = await Consume(_w.Input(quantity: 6));

        Assert.False(result.Allowed);
        Assert.Equal("MEMBERSHIP_BENEFIT_LIMIT_REACHED", result.Code);
        Assert.Equal(0, result.Used);
        Assert.Equal(0, Assert.Single(_w.Store.Rows<MembershipAllowanceUsage>()).Quantity);
    }

    [Fact, UnitCase("FN-028-01", "UTCID22", "A", Pre = "B2B connection allowance is consumed only by b2b-networking", Input = "Consume from 'other-service'",
        Return = "Nothing charged", Exception = "BusinessException 403 BENEFIT_CALLER_FORBIDDEN")]
    public async Task FN028_01_UTCID22_WrongSourceServiceCannotConsumeBenefit()
    {
        _w.Seed();

        await Expect.Failure(() => Consume(_w.Input()with { SourceService = "other-service" }), "BENEFIT_CALLER_FORBIDDEN", status: 403);
        Assert.Empty(_w.Store.Rows<MembershipAllowanceUsage>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-028-01", "UTCID23", "A", Pre = "Key already consumed one unit", Input = "Same key, quantity 2",
        Return = "Original charge retained", Exception = "BusinessException:409")]
    public async Task FN028_01_UTCID23_SameIdempotencyKeyCannotChangeRequestedQuantity()
    {
        _w.Seed();

        await Consume();

        await Expect.Failure(() => Consume(_w.Input(quantity: 2)), "BENEFIT_IDEMPOTENCY_CONFLICT");
        Assert.Equal(1, _w.Store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-028-01", "UTCID28", "B", Pre = "Membership allows 10 questions; platform ceiling 5", Input = "Consume 6 questions",
        Return = "Lower authoritative ceiling enforced", Exception = "None")]
    public async Task FN028_01_UTCID28_AiAllowanceIsCappedByPurchasedPlatformCeiling()
    {
        _w.Seed();
        _w.Quota.Questions = 5;

        var result = await Consume(_w.Input(quantity: 6, code: PackageAllowances.AiQuestions));

        Assert.False(result.Allowed);
        Assert.Equal(5, result.Limit);
        Assert.Equal(0, result.Used);
        Assert.Equal(0, Assert.Single(_w.Store.Rows<MembershipAllowanceUsage>()).Quantity);
    }
}
