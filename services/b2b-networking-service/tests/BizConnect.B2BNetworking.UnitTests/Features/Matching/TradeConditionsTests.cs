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

    // FN-036-01 View recommended posts and partners
    [Fact, UnitCase("FN-036-01", "UTCID15", "N", Pre = "Buyer needs 800.000 cái", Input = "seller has 1.000.000 cái", Return = "QUANTITY MET")]
    public void FN036_01_UTCID15_BuyerQuantityMet()
    {
        var x = Condition("BUY", Trade(800000, Cai), Trade(1000000, Cai), "QUANTITY");
        Assert.Equal((TradeConditions.Met, "Bên bán có 1.000.000 cái, đáp ứng nhu cầu 800.000 cái."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID16", "N", Pre = "Buyer needs 800.000 cái", Input = "seller has 200.000 cái", Return = "QUANTITY NOT_MET, covers 25%")]
    public void FN036_01_UTCID16_BuyerQuantityShowsCoverage()
    {
        var x = Condition("BUY", Trade(800000, Cai), Trade(200000, Cai), "QUANTITY");
        Assert.Equal((TradeConditions.NotMet, "Bên bán có 200.000 cái, đáp ứng 25% nhu cầu 800.000 cái."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID17", "N", Pre = "Seller offers 800.000 cái", Input = "buyer needs 1.000.000 cái", Return = "QUANTITY MET (buyer takes it all)")]
    public void FN036_01_UTCID17_SellerQuantityMetWhenBuyerTakesAll()
    {
        var x = Condition("SELL", Trade(800000, Cai), Trade(1000000, Cai), "QUANTITY");
        Assert.Equal((TradeConditions.Met, "Bên mua cần 1.000.000 cái, đủ để mua hết 800.000 cái của bạn."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID18", "N", Pre = "Seller offers 800.000 cái", Input = "buyer needs 200.000 cái", Return = "QUANTITY NOT_MET, 600.000 cái left")]
    public void FN036_01_UTCID18_SellerQuantityShowsRemainder()
    {
        var x = Condition("SELL", Trade(800000, Cai), Trade(200000, Cai), "QUANTITY");
        Assert.Equal((TradeConditions.NotMet, "Bên mua cần 200.000 cái; bạn bán được 25%, còn dư 600.000 cái."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID19", "N", Pre = "Buyer needs 100 tấn", Input = "seller 2.000 bao, 1 bao = 50 kg", Return = "QUANTITY MET with converted amount")]
    public void FN036_01_UTCID19_ConvertedQuantityShowsOriginal()
    {
        var x = Condition("BUY", Trade(100, Tan), Trade(2000, Bao, pack: 50, packUnit: Kg), "QUANTITY");
        Assert.Equal((TradeConditions.Met, "Bên bán có 2.000 bao (= 100 tấn), đáp ứng nhu cầu 100 tấn."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID20", "A", Pre = "Buyer in kg", Input = "seller in lít", Return = "QUANTITY UNKNOWN (no conversion)")]
    public void FN036_01_UTCID20_IncomparableUnitsAreUnknown()
    {
        var x = Condition("BUY", Trade(100, Kg), Trade(100, Lit), "QUANTITY");
        Assert.Equal((TradeConditions.Unknown, "Hai bên dùng đơn vị khác nhau, chưa quy đổi được."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID21", "A", Pre = "Buyer needs 100 cái", Input = "seller states no quantity", Return = "QUANTITY UNKNOWN")]
    public void FN036_01_UTCID21_MissingQuantityIsUnknown() =>
        Assert.Equal(TradeConditions.Unknown, Condition("BUY", Trade(100, Cai), Trade(null, null), "QUANTITY").Status);

    [Fact, UnitCase("FN-036-01", "UTCID22", "N", Pre = "Buyer budget 300 đ/cái", Input = "seller 12.000 đ/thùng, 1 thùng = 50 cái", Return = "PRICE MET at 240 đ/cái")]
    public void FN036_01_UTCID22_UnitPriceIsConverted()
    {
        var x = Condition("BUY", Trade(1000, Cai, 300, "PER_UNIT"), Trade(100, Thung, 12000, "PER_UNIT", pack: 50, packUnit: Cai), "PRICE");
        Assert.Equal((TradeConditions.Met, "Giá chào 240 đ/cái (giá gốc 12.000 đ/thùng) nằm trong ngân sách 300 đ/cái."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID23", "N", Pre = "Buyer budget 1.250 đ/cái", Input = "seller 1.300 đ/cái", Return = "PRICE NOT_MET, over by 4%")]
    public void FN036_01_UTCID23_PriceGapIsShown()
    {
        var x = Condition("BUY", Trade(1000, Cai, 1250, "PER_UNIT"), Trade(1000, Cai, 1300, "PER_UNIT"), "PRICE");
        Assert.Equal((TradeConditions.NotMet, "Giá chào 1.300 đ/cái vượt ngân sách 1.250 đ/cái (vượt 4%)."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID24", "N", Pre = "Buyer: 100 tấn, total budget 1.000.000.000 đ", Input = "seller 9.000 đ/kg", Return = "PRICE MET, cost 900.000.000 đ")]
    public void FN036_01_UTCID24_TotalBudgetAgainstConvertedUnitPrice()
    {
        var x = Condition("BUY", Trade(100, Tan, 1000000000), Trade(200000, Kg, 9000, "PER_UNIT"), "PRICE");
        Assert.Equal((TradeConditions.Met, "Chi phí theo đơn giá bán cho 100 tấn: 900.000.000 đ; ngân sách tổng 1.000.000.000 đ."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID25", "A", Pre = "Buyer budget per cái", Input = "seller lot price (TOTAL)", Return = "PRICE UNKNOWN (lot not split)")]
    public void FN036_01_UTCID25_LotPriceIsNotSplit() =>
        Assert.Equal(TradeConditions.Unknown, Condition("BUY", Trade(1000, Cai, 1250, "PER_UNIT"), Trade(300000, Cai, 330000000), "PRICE").Status);

    [Fact, UnitCase("FN-036-01", "UTCID26", "B", Pre = "Buyer: 1 tấn, total 20.000.000 đ", Input = "seller: 1.000 kg, total 19.000.000 đ", Return = "PRICE MET (same converted quantity)")]
    public void FN036_01_UTCID26_LotPricesForSameConvertedQuantity() =>
        Assert.Equal(TradeConditions.Met, Condition("BUY", Trade(1, Tan, 20000000), Trade(1000, Kg, 19000000), "PRICE").Status);

    [Fact, UnitCase("FN-036-01", "UTCID27", "N", Pre = "Buyer needs 100.000 cái", Input = "seller minimum order 500.000 cái", Return = "MIN_ORDER NOT_MET")]
    public void FN036_01_UTCID27_BuyerBelowSellerMinimum()
    {
        var x = Condition("BUY", Trade(100000, Cai), Trade(1000000, Cai, minOrder: 500000), "MIN_ORDER");
        Assert.Equal((TradeConditions.NotMet, "Bên bán chỉ nhận đơn từ 500.000 cái; bạn cần 100.000 cái."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID28", "N", Pre = "Seller: 1.000.000 cái, minimum 500.000 cái", Input = "buyer needs 800.000 cái", Return = "MIN_ORDER MET")]
    public void FN036_01_UTCID28_SellerSeesBuyerReachesMinimum()
    {
        var x = Condition("SELL", Trade(1000000, Cai, minOrder: 500000), Trade(800000, Cai), "MIN_ORDER");
        Assert.Equal((TradeConditions.Met, "Bên mua cần 800.000 cái, đạt đơn tối thiểu 500.000 cái của bạn."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID29", "B", Pre = "Seller states no minimum order", Input = "any buyer", Return = "No MIN_ORDER condition; PRICE, QUANTITY, TIME")]
    public void FN036_01_UTCID29_NoMinimumNoCondition() =>
        Assert.Equal(["PRICE", "QUANTITY", "TIME"], TradeConditions.Evaluate("BUY", Trade(10, Cai), "cái", Post("SELL", Trade(20, Cai)), Units).Select(x => x.Code));

    [Fact, UnitCase("FN-036-01", "UTCID30", "N", Pre = "Buyer needs 4.000 cái", Input = "seller minimum 100 thùng, 1 thùng = 50 cái", Return = "MIN_ORDER NOT_MET at 5.000 cái")]
    public void FN036_01_UTCID30_MinimumIsConverted()
    {
        var x = Condition("BUY", Trade(4000, Cai), Trade(1000, Thung, minOrder: 100, pack: 50, packUnit: Cai), "MIN_ORDER");
        Assert.Equal((TradeConditions.NotMet, "Bên bán chỉ nhận đơn từ 5.000 cái; bạn cần 4.000 cái."), (x.Status, x.Detail));
    }

    [Fact, UnitCase("FN-036-01", "UTCID31", "N", Pre = "Seller asks 1.300 đ/cái", Input = "buyer budget 1.250 đ/cái", Return = "PRICE NOT_MET, over by 4%")]
    public void FN036_01_UTCID31_SellerSeesBuyerBudget()
    {
        var x = Condition("SELL", Trade(1000, Cai, 1300, "PER_UNIT"), Trade(1000, Cai, 1250, "PER_UNIT"), "PRICE");
        Assert.Equal((TradeConditions.NotMet, "Giá chào 1.300 đ/cái vượt ngân sách 1.250 đ/cái (vượt 4%)."), (x.Status, x.Detail));
    }
}
