using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.Testing;
using Xunit;
using static BizConnect.B2BNetworking.UnitTests.Features.Matching.TradeTestData;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>Quantities of two posts are compared through packaging and standard units, never guessed.</summary>
public sealed class UnitConversionTests
{
    // FN-036-01 View recommended posts and partners
    [Fact, UnitCase("FN-036-01", "UTCID05", "N", Pre = "Catalog kg, tấn = 1000 kg", Input = "800 kg vs 500 kg", Return = "Ratio 1 (same unit)")]
    public void FN036_01_UTCID05_SameUnit() => Assert.Equal(1m, UnitConversion.Ratio(Trade(800, Kg), Trade(500, Kg), Units));

    [Fact, UnitCase("FN-036-01", "UTCID06", "N", Pre = "Catalog tấn = 1000 kg", Input = "from tấn to kg", Return = "1 tấn = 1000 kg")]
    public void FN036_01_UTCID06_StandardConversion() => Assert.Equal(1000m, UnitConversion.Ratio(Trade(1, Tan), Trade(1000, Kg), Units));

    [Fact, UnitCase("FN-036-01", "UTCID07", "N", Pre = "Seller declares 1 bao = 50 kg", Input = "from bao to tấn", Return = "1 bao = 0.05 tấn")]
    public void FN036_01_UTCID07_PackagingThenStandard() =>
        Assert.Equal(0.05m, UnitConversion.Ratio(Trade(2000, Bao, pack: 50, packUnit: Kg), Trade(100, Tan), Units));

    [Fact, UnitCase("FN-036-01", "UTCID08", "N", Pre = "Seller declares 1 thùng = 50 cái", Input = "from thùng to cái", Return = "1 thùng = 50 cái")]
    public void FN036_01_UTCID08_PackagingToCount() =>
        Assert.Equal(50m, UnitConversion.Ratio(Trade(16000, Thung, pack: 50, packUnit: Cai), Trade(800000, Cai), Units));

    [Fact, UnitCase("FN-036-01", "UTCID09", "N", Pre = "Catalog tá = 12 cái", Input = "from tá to cái", Return = "1 tá = 12 cái")]
    public void FN036_01_UTCID09_DozenToPiece() => Assert.Equal(12m, UnitConversion.Ratio(Trade(10, Ta), Trade(120, Cai), Units));

    [Fact, UnitCase("FN-036-01", "UTCID10", "A", Pre = "kg and lít have no conversion", Input = "from kg to lít", Return = "Not comparable (null)")]
    public void FN036_01_UTCID10_MassAndVolumeNotConverted() => Assert.Null(UnitConversion.Ratio(Trade(1, Kg), Trade(1, Lit), Units));

    [Fact, UnitCase("FN-036-01", "UTCID11", "A", Pre = "bao without declared packaging", Input = "from bao to kg", Return = "Not comparable (null)")]
    public void FN036_01_UTCID11_UndeclaredPackagingNotGuessed() => Assert.Null(UnitConversion.Ratio(Trade(10, Bao), Trade(500, Kg), Units));

    [Fact, UnitCase("FN-036-01", "UTCID12", "B", Pre = "Only one post declares 1 thùng = 50 cái", Input = "thùng vs thùng", Return = "Ratio 1 (same unit)")]
    public void FN036_01_UTCID12_SameUnitWithOneSidedPackaging() =>
        Assert.Equal(1m, UnitConversion.Ratio(Trade(10, Thung, pack: 50, packUnit: Cai), Trade(10, Thung), Units));

    [Fact, UnitCase("FN-036-01", "UTCID13", "N", Pre = "1 thùng = 48 cái vs 1 thùng = 24 cái", Input = "thùng (48) to thùng (24)", Return = "Ratio 2 through cái")]
    public void FN036_01_UTCID13_DifferentPackagingOfSameUnit() =>
        Assert.Equal(2m, UnitConversion.Ratio(Trade(10, Thung, pack: 48, packUnit: Cai), Trade(10, Thung, pack: 24, packUnit: Cai), Units));

    [Fact, UnitCase("FN-036-01", "UTCID14", "A", Pre = "tá belongs to cái only", Input = "from tá to quả", Return = "Not comparable (null)")]
    public void FN036_01_UTCID14_DozenIsNotFruit() => Assert.Null(UnitConversion.Ratio(Trade(1, Ta), Trade(12, Qua), Units));
}
