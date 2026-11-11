using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.Testing;
using Xunit;
using static BizConnect.B2BNetworking.UnitTests.Features.Matching.TradeTestData;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>Sourcing plans for BUY posts and distribution plans for SELL posts, over the most relevant recommendations.</summary>
public sealed class SupplyPlanTests
{
    private static readonly DateTimeOffset From = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), Until = new(2026, 12, 31, 0, 0, 0, TimeSpan.Zero);
    private static readonly MatchingSubject Cups = Subject("BUY", Trade(800000, Cai, 1000000000));

    [Fact, UnitCase("FN-036-01", "UTCID15", "B", Pre = "Plans combine the 10 most relevant items", Input = "ranks 1-10 hold 50.000 each; rank 11 holds 2.000.000",
        Return = "PARTIAL; rank 11 is not used")]
    public void FN036_01_UTCID15_OnlyMostRelevantAreCombined()
    {
        var subject = Subject("BUY", Trade(1000000, Cai));
        var partners = Enumerable.Range(1, 10).Select(rank => Partner(subject, rank, Trade(50000, Cai))).Append(Partner(subject, 11, Trade(2000000, Cai))).ToArray();
        var plan = Plan(subject, partners);

        Assert.Equal("PARTIAL", plan.Status);
        Assert.DoesNotContain(plan.Parts, x => x.Rank == 11);
    }

    [Fact, UnitCase("FN-036-01", "UTCID16", "B", Pre = "Seller offers 800.000 cái, minimum 100.000", Input = "buyers 380k, 350k, 120k",
        Return = "PARTIAL 730.000; 70.000 left below the minimum")]
    public void FN036_01_UTCID16_RemainderBelowMinimumStops()
    {
        var subject = Subject("SELL", Trade(800000, Cai, minOrder: 100000));
        var plan = Plan(subject, Partner(subject, 1, Trade(380000, Cai)), Partner(subject, 2, Trade(350000, Cai)), Partner(subject, 3, Trade(120000, Cai)));

        Assert.Equal(("PARTIAL", 730000m), (plan.Status, plan.AllocatedQuantity));
        Assert.Contains("Còn 70.000 cái chưa phân bổ vì nhỏ hơn đơn tối thiểu của bạn.", plan.Notes);
        Assert.Contains("Bán được 730.000 cái / 800.000 cái (91%).", plan.Notes);
    }

    [Fact, UnitCase("FN-036-01", "UTCID17", "B", Pre = "Subject is neither BUY nor SELL", Input = "classification 'OTHER'", Return = "No plan (null)")]
    public void FN036_01_UTCID17_OtherSubjectsHaveNoPlan() =>
        Assert.Null(SupplyPlans.Build(Cups with { Classification = "OTHER" }, [], Units, 10));
}
