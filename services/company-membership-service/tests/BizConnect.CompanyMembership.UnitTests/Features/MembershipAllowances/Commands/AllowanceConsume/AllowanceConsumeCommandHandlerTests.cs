using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipAllowances.Commands.AllowanceConsume;

public sealed class AllowanceConsumeCommandHandlerTests
{
    private readonly MembershipAllowanceWorld _w = new();

    private Task<AllowanceDecision> Consume(AllowanceConsumeInput? input = null) =>
        new AllowanceConsumeCommandHandler(_w.Actions()).Handle(new(input ?? _w.Input()), default);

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

    [Fact]
    public async Task WrongSourceServiceCannotConsumeBenefit()
    {
        _w.Seed();

        await Expect.Failure(() => Consume(_w.Input()with { SourceService = "other-service" }), "BENEFIT_CALLER_FORBIDDEN", status: 403);
        Assert.Empty(_w.Store.Rows<MembershipAllowanceUsage>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task SameIdempotencyKeyCannotChangeRequestedQuantity()
    {
        _w.Seed();

        await Consume();

        await Expect.Failure(() => Consume(_w.Input(quantity: 2)), "BENEFIT_IDEMPOTENCY_CONFLICT");
        Assert.Equal(1, _w.Store.Rows<MembershipAllowanceUsage>().Sum(u => u.Quantity));
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task AiAllowanceIsCappedByPurchasedPlatformCeiling()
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
