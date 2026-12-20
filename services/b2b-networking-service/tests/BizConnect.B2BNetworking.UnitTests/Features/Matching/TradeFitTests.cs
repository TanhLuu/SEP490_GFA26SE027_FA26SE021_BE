using BizConnect.B2BNetworking.Application.Features.Matching;
using Xunit;
using static BizConnect.B2BNetworking.UnitTests.Features.Matching.TradeTestData;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>Display order: relevance times the trade factor, computed when a list is read.</summary>
public sealed class TradeFitTests
{
    private static TradeCondition C(string code, string status, double? share = null) => new(code, status, "", share);

    [Fact]
    public void MetTermsAreOneUnknownIsNeutralAndAPartialQuantityCountsByItsShare()
    {
        Assert.Equal(1.0, TradeFit.Factor([C("PRICE", "MET"), C("QUANTITY", "MET")], service: false), 6);
        Assert.Equal(TradeFit.MinFactor + 0.2 * TradeFit.UnknownValue, TradeFit.Factor([C("PRICE", "UNKNOWN")], false), 6);
        Assert.Equal(TradeFit.MinFactor + 0.2 * 0.3, TradeFit.Factor([C("QUANTITY", "NOT_MET", 0.3)], false), 6);
        Assert.Equal(TradeFit.MinFactor + 0.2 * TradeFit.UnknownValue, TradeFit.Factor([], false), 6);
    }

    [Fact]
    public void AServiceIsNotRankedByQuantity() =>
        Assert.Equal(1.0, TradeFit.Factor([C("PRICE", "MET"), C("QUANTITY", "NOT_MET", 0.5), C("MIN_ORDER", "NOT_MET")], service: true), 6);

    [Fact]
    public void EquallyRelevantPartnersMeetingTheTermsComeFirstButRelevanceStillDominates()
    {
        var items = new[]
        {
            (Name: "thiếu hàng", Score: 0.95, Conditions: (IReadOnlyList<TradeCondition>)[C("QUANTITY", "NOT_MET", 0.3), C("PRICE", "MET")]),
            (Name: "đủ hàng", Score: 0.95, Conditions: (IReadOnlyList<TradeCondition>)[C("QUANTITY", "MET"), C("PRICE", "MET")]),
            (Name: "ít liên quan", Score: 0.60, Conditions: (IReadOnlyList<TradeCondition>)[C("QUANTITY", "MET"), C("PRICE", "MET")]),
        };

        var ordered = TradeFit.Order(items, x => x.Score, x => x.Conditions, service: false).Select(x => x.Name);

        Assert.Equal(["đủ hàng", "thiếu hàng", "ít liên quan"], ordered);
    }

    [Theory]
    [InlineData("Quận 7, TP. Hồ Chí Minh", "Huyện Củ Chi, TP. Hồ Chí Minh", "MET")]
    [InlineData("Quận 1, TP HCM", "Quận Tân Phú, Thành phố Hồ Chí Minh", "MET")]
    [InlineData("Quận Tân Phú, TP. Hồ Chí Minh", "Quận Long Biên, Hà Nội", "NOT_MET")]
    [InlineData("Quận Tân Phú, TP. Hồ Chí Minh", null, "UNKNOWN")]
    public void PlacesAreComparedByProvince(string mine, string? theirs, string status)
    {
        var conditions = TradeConditions.Evaluate("BUY", Trade(10, Tan, location: mine), "tấn", Post("SELL", Trade(20, Tan, location: theirs)), Units);

        Assert.Equal(status, Assert.Single(conditions, x => x.Code == "LOCATION").Status);
    }

    [Fact]
    public void APartialQuantityCarriesTheShareCovered()
    {
        var conditions = TradeConditions.Evaluate("BUY", Trade(10, Tan), "tấn", Post("SELL", Trade(3000, Kg)), Units);

        Assert.Equal(0.3, Assert.Single(conditions, x => x.Code == "QUANTITY").Share!.Value, 6);
    }
}
