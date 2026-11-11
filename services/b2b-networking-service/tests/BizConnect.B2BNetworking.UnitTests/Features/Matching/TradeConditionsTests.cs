using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.Testing;
using Xunit;
using static BizConnect.B2BNetworking.UnitTests.Features.Matching.TradeTestData;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>Trade terms of a recommendation, seen by the owner of the post (buyer or seller).</summary>
public sealed class TradeConditionsTests
{
    private static TradeCondition Condition(string direction, BusinessNeedTradeDetails mine, BusinessNeedTradeDetails theirs, string code) =>
        Assert.Single(TradeConditions.Evaluate(direction, mine, Name(mine.UnitId), Post(direction == "BUY" ? "SELL" : "BUY", theirs), Units), x => x.Code == code);

    [Fact, UnitCase("FN-036-01", "UTCID13", "B", Pre = "Buyer: 1 tấn, total 20.000.000 đ", Input = "seller: 1.000 kg, total 19.000.000 đ", Return = "PRICE MET (same converted quantity)")]
    public void FN036_01_UTCID13_LotPricesForSameConvertedQuantity() =>
        Assert.Equal(TradeConditions.Met, Condition("BUY", Trade(1, Tan, 20000000), Trade(1000, Kg, 19000000), "PRICE").Status);

    [Fact, UnitCase("FN-036-01", "UTCID14", "B", Pre = "Seller states no minimum order", Input = "any buyer", Return = "No MIN_ORDER condition; PRICE, QUANTITY, TIME")]
    public void FN036_01_UTCID14_NoMinimumNoCondition() =>
        Assert.Equal(["PRICE", "QUANTITY", "TIME"], TradeConditions.Evaluate("BUY", Trade(10, Cai), "cái", Post("SELL", Trade(20, Cai)), Units).Select(x => x.Code));

}
