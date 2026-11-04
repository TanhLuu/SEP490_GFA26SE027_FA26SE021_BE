using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Commands;

// FN-028-04 Enforce membership allowances and platform quotas
public sealed class AllowanceConsumeTests
{
    private readonly MembershipAllowanceWorld _w = new();

    private Task<AllowanceDecision> Consume(AllowanceConsumeInput? input = null) =>
        new AllowanceConsumeCommandHandler(_w.Actions()).Handle(new(input ?? _w.Input()), default);

    [Fact, UnitCase("FN-028-04", "UTCID02", "N", Pre = "Valid stored state", Input = "Valid request; then replay the same request",
        Return = "Expected result and side effects; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN028_04_UTCID02_ConsumesPurchasedAllowanceExactlyOnce()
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

    [Fact, UnitCase("FN-028-04", "UTCID03", "B", Pre = "Purchased connection limit 5", Input = "Quantity 6",
        Return = "Denial snapshot stored without charge", Exception = "None")]
    public async Task FN028_04_UTCID03_OverLimitDecisionDoesNotChargeUsage()
    {
        _w.Seed();

        var result = await Consume(_w.Input(quantity: 6));

        Assert.False(result.Allowed);
        Assert.Equal("MEMBERSHIP_BENEFIT_LIMIT_REACHED", result.Code);
        Assert.Equal(0, result.Used);
        Assert.Equal(0, Assert.Single(_w.Store.Rows<MembershipAllowanceUsage>()).Quantity);
    }

    [Fact, UnitCase("FN-028-04", "UTCID04", "A", Pre = "Valid stored state", Input = "Untrusted caller for B2B connection allowance",
        Return = "No charge", Exception = "BusinessException:403")]
    public async Task FN028_04_UTCID04_WrongSourceServiceCannotConsumeBenefit()
    {
        _w.Seed();

        await Expect.Failure(() => Consume(_w.Input()with { SourceService = "other-service" }), "BENEFIT_CALLER_FORBIDDEN", status: 403);
        Assert.Empty(_w.Store.Rows<MembershipAllowanceUsage>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-028-04", "UTCID05", "A", Pre = "Key already consumed one unit", Input = "Same key, quantity 2",
        Return = "Original charge retained", Exception = "BusinessException:409")]
    public async Task FN028_04_UTCID05_SameIdempotencyKeyCannotChangeRequestedQuantity()
    {
        _w.Seed();

        await Consume();

        await Expect.Failure(() => Consume(_w.Input(quantity: 2)), "BENEFIT_IDEMPOTENCY_CONFLICT");
        Assert.Equal(1, _w.Store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-028-04", "UTCID06", "B", Pre = "Membership allows 10 questions; platform ceiling 5", Input = "Consume 6 questions",
        Return = "Lower authoritative ceiling enforced", Exception = "None")]
    public async Task FN028_04_UTCID06_AiAllowanceIsCappedByPurchasedPlatformCeiling()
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
