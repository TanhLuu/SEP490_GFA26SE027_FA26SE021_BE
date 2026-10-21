using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class TradeConditionTests
{
    private static readonly Guid Box = Guid.NewGuid(), Kilogram = Guid.NewGuid();
    private static MatchingPost Offer(BusinessNeedTradeDetails trade) =>
        new(Guid.NewGuid(), "SELL", "Thùng carton 5 lớp", "Giao toàn miền Bắc", trade, "thùng");
    private static string Status(IReadOnlyList<TradeCondition> conditions, string code) => conditions.Single(x => x.Code == code).Status;

    [Fact] public void ComparableTermsAreMetOrNotMetFromTheBuyersPointOfView()
    {
        var need = new BusinessNeedTradeDetails(Price: 15000, PriceBasis: "PER_UNIT", Quantity: 1000, UnitId: Box, Location: "Hà Nội",
            RequiredFrom: new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), RequiredUntil: new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero));
        var cheap = Offer(new(Price: 12000, PriceBasis: "PER_UNIT", Quantity: 5000, UnitId: Box, Location: "TP. Hà Nội",
            RequiredFrom: new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero)));
        var met = TradeConditions.Evaluate("BUY", need, "thùng", cheap);
        Assert.Equal(["PRICE", "QUANTITY", "TIME"], met.Select(x => x.Code));
        Assert.Equal(["MET", "MET", "MET"], met.Select(x => x.Status));
        Assert.Contains("12.000 đ/thùng", met[0].Detail);
        var dear = Offer(new(Price: 18000, PriceBasis: "PER_UNIT", Quantity: 500, UnitId: Box,
            RequiredUntil: new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero)));
        var missed = TradeConditions.Evaluate("BUY", need, "thùng", dear);
        Assert.Equal("NOT_MET", Status(missed, "PRICE"));
        Assert.Equal("NOT_MET", Status(missed, "QUANTITY"));
        Assert.Equal("NOT_MET", Status(missed, "TIME"));
        // The seller's own post is compared the same way: its offer against the buyer's budget.
        Assert.Equal("MET", Status(TradeConditions.Evaluate("SELL", cheap.Trade, "thùng", new MatchingPost(Guid.NewGuid(), "BUY", "Cần thùng", "", need, "thùng")), "PRICE"));
    }

    [Fact] public void MissingOrIncomparableDataIsNeverReportedAsNotMet()
    {
        var need = new BusinessNeedTradeDetails(Price: 15000, PriceBasis: "PER_UNIT", Quantity: 1000, UnitId: Box, Location: "Hà Nội");
        var otherUnit = TradeConditions.Evaluate("BUY", need, "thùng", Offer(new(Price: 9000, PriceBasis: "PER_UNIT", Quantity: 10, UnitId: Kilogram, Location: "Đà Nẵng")));
        Assert.All(otherUnit, x => Assert.Equal("UNKNOWN", x.Status));
        // Places are present on both posts but are not a compared term.
        Assert.DoesNotContain(otherUnit, x => x.Code == "LOCATION");
        var total = TradeConditions.Evaluate("BUY", need with { PriceBasis = "TOTAL", Quantity = null }, "thùng", Offer(new(Price: 1, PriceBasis: "PER_UNIT", UnitId: Box)));
        Assert.Equal("UNKNOWN", Status(total, "PRICE"));
        Assert.Contains("Cần số lượng mua", total[0].Detail);
        Assert.All(TradeConditions.Evaluate("BUY", null, null, Offer(new())), x => Assert.Equal("UNKNOWN", x.Status));
        Assert.Empty(TradeConditions.Evaluate("BUY", need, "thùng", null));
    }

    [Fact] public void ProfileMarksEachPostAsItsOwnSectionWithTheCompanyContext()
    {
        var post = new MatchingPost(Guid.NewGuid(), "SELL", "Thùng carton", "Sản xuất theo yêu cầu");
        var company = new MatchingCompany(Guid.NewGuid(), "An Phát", "Bao bì giấy", 1, [new(Guid.NewGuid(), "Bao bì")], [post]);
        var profile = MatchingText.Profile(company);
        Assert.Equal("An Phát\nNgành nghề: Bao bì\nGiới thiệu: Bao bì giấy", profile);
        Assert.Contains("SELL: Thùng carton", MatchingText.Post(company, post));
        Assert.StartsWith("profile7.1.", MatchingText.ProfileVersion(company));
    }

}
