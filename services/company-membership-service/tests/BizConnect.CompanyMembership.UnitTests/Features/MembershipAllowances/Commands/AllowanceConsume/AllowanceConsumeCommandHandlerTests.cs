using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Commands.AllowanceConsume;

/// <summary>
/// Purchased membership allowances are consumed once per idempotency key. A request over the limit or from the wrong source service is not charged.
/// </summary>
[Trait("Scope", "Core")]
public sealed class AllowanceConsumeCommandHandlerTests
{
    private readonly MembershipAllowanceWorld _w = new();

    private Task<AllowanceDecision> Consume(AllowanceConsumeInput? input = null) =>
        new AllowanceConsumeCommandHandler(_w.Actions()).Handle(new(input ?? _w.Input()), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ConsumesPurchasedAllowanceExactlyOnce()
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

    [Trait("Type", "A")]
    [Fact]
    public async Task OverLimitDecisionDoesNotChargeUsage()
    {
        _w.Seed();

        var result = await Consume(_w.Input(quantity: 6));

        Assert.False(result.Allowed);
        Assert.Equal("MEMBERSHIP_BENEFIT_LIMIT_REACHED", result.Code);
        Assert.Equal(0, result.Used);
        Assert.Equal(0, Assert.Single(_w.Store.Rows<MembershipAllowanceUsage>()).Quantity);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task WrongSourceServiceCannotConsumeBenefit()
    {
        _w.Seed();

        await Expect.Failure(() => Consume(_w.Input() with { SourceService = "other-service" }), "BENEFIT_CALLER_FORBIDDEN", status: 403);
        Assert.Empty(_w.Store.Rows<MembershipAllowanceUsage>());
        Assert.Equal(0, _w.Store.Saves);
    }

    // Rejoining, changing and renewing a package reuse the member id. The start of the paid term resets monthly benefits.
    [Trait("Type", "B")]
    [Theory]
    [InlineData(PackageAllowances.AiQuestions, "aiQuestionsPerMonth", 10)]
    [InlineData(PackageAllowances.Connections, "connectionRequestsPerMonth", 5)]
    [InlineData(PackageAllowances.Meetings, "meetingRequestsPerMonth", 5)]
    public async Task NewTermResetsMonthlyUsageAndIgnoresLateRelease(string code, string field, long limit)
    {
        _w.Seed();
        var old = _w.Input("old", limit, code);
        var charge = await Consume(old);
        Assert.True(charge.Allowed);
        Assert.False((await Consume(_w.Input("exhausted", 1, code))).Allowed);

        _w.Clock.Now = _w.Clock.Now.AddMinutes(5);
        var member = Assert.Single(_w.Store.Rows<Membership>());
        Assert.Single(_w.Store.Rows<MembershipPackageSubscription>()).StartsAt = _w.Clock.Now;
        async Task<MembershipAllowanceView> Read() =>
            (await _w.Actions().AllowanceReadUsageAsync(member.TenantId, member.CompanyId, default))
                .Allowances.Single(x => x.FieldName == field);

        Assert.Equal(limit, (await Read()).Remaining);
        var first = await Consume(_w.Input("fresh", 1, code));
        Assert.True(first.Allowed);
        Assert.Equal(1, first.Used);
        await _w.Actions().AllowanceReleaseAsync(old with { IdempotencyKey = "late", ConsumptionId = charge.ConsumptionId }, default);
        Assert.Equal(limit - 1, (await Read()).Remaining);
        Assert.Equal(2, (await Consume(_w.Input("second", 1, code))).Used);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task PrepaidRenewalKeepsUsageAndNewTermKeepsOpenPostSlots()
    {
        _w.Seed();
        await Consume(_w.Input("question", 2, PackageAllowances.AiQuestions));
        await Consume(_w.Input("open", 1, PackageAllowances.OpenNeeds));
        var member = Assert.Single(_w.Store.Rows<Membership>());
        member.EndsAt = _w.Clock.Now.AddYears(2);
        Assert.Equal(3, (await Consume(_w.Input("renewed", 1, PackageAllowances.AiQuestions))).Used);
        _w.Clock.Now = _w.Clock.Now.AddMinutes(1);
        Assert.Single(_w.Store.Rows<MembershipPackageSubscription>()).StartsAt = _w.Clock.Now;
        Assert.Equal(2, (await Consume(_w.Input("open2", 1, PackageAllowances.OpenNeeds))).Used);
    }
}
