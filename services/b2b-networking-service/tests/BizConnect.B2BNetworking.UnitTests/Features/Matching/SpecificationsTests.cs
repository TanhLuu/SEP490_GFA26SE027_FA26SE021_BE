using BizConnect.B2BNetworking.Application.Features.Matching;
using Xunit;
using static BizConnect.B2BNetworking.UnitTests.Features.Matching.TradeTestData;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>Measured specifications of two posts: the AI judges the product, these values are compared in code.</summary>
public sealed class SpecificationsTests
{
    [Theory]
    [InlineData("Giấy kraft cuộn 150gsm", "Định lượng 150gsm, khổ 1,4 m", "Giấy kraft cuộn 150 g/m2", "khổ 140 cm")]
    [InlineData("Giấy kraft cuộn", "Định lượng 150gsm", "Giấy kraft cuộn 120-200gsm", "")] // a range covers the need
    [InlineData("Màng PE", "Dày tối thiểu 20 mic", "Màng PE 25 micron", null)] // a lower limit
    [InlineData("Sơn nước", "Thùng 18 lít", "Sơn nước 18000 ml", null)]
    [InlineData("Pallet nhựa 1200x1000 mm", null, "Pallet nhựa", "Kích thước 1200 x 1000 mm")]
    public void SameMeasuresMeet(string myTitle, string? mySpec, string theirTitle, string? theirSpec)
    {
        var condition = Specifications.Compare(myTitle, mySpec, theirTitle, theirSpec);

        Assert.Equal(TradeConditions.Met, condition?.Status);
    }

    [Fact]
    public void ADifferentMeasureOfTheSameKindIsNotMetAndNamed()
    {
        var condition = Specifications.Compare("Giấy kraft cuộn 150gsm", "Định lượng 150gsm, khổ 1,4 m", "Giấy kraft cuộn 80gsm", "khổ 1,4 m");

        Assert.Equal(TradeConditions.NotMet, condition?.Status);
        Assert.Equal("Quy cách khác: định lượng bạn ghi 150gsm, đối tác ghi 80gsm.", condition!.Detail);
    }

    [Fact]
    public void AnUpperLimitExcludesLargerValues()
    {
        Assert.Equal(TradeConditions.NotMet, Specifications.Compare("Xe tải", "tải trọng dưới 2 tấn", "Xe tải 15 tấn", null)?.Status);
        Assert.Equal(TradeConditions.Met, Specifications.Compare("Xe tải", "tải trọng dưới 2 tấn", "Xe tải 1,5 tấn", null)?.Status);
    }

    [Theory]
    [InlineData("Giấy kraft cuộn 150gsm", "Giấy kraft cuộn")] // only one post states a measure
    [InlineData("Giấy kraft 150gsm", "Giấy kraft khổ 1,4 m")] // different kinds are not compared
    [InlineData("Hạt nhựa PP, chỉ số chảy 10 g/10 phút", "Hạt nhựa PP, chỉ số chảy 25 g/10 phút")] // rates are not sizes
    [InlineData("Độ ẩm dưới 8%", "Độ trắng 60%")] // percentages can measure anything
    [InlineData("Giá 17.000 đ/kg", "Giá 15.000 đ/kg")]
    [InlineData("Gạo ST25", "Gạo ST24")] // product codes are not measures
    public void NothingComparableGivesNoCondition(string mine, string theirs) =>
        Assert.Null(Specifications.Compare(mine, null, theirs, null));

    [Fact]
    public void TradeConditionsAddTheSpecificationOnlyWhenBothPostsMeasureIt()
    {
        var subject = Trade(10, Tan, specification: "Định lượng 150gsm");

        var measured = TradeConditions.Evaluate("BUY", subject, "tấn", Post("SELL", Trade(20, Tan), "Giấy kraft cuộn 80gsm"), Units, "Cần mua giấy kraft cuộn");
        var unmeasured = TradeConditions.Evaluate("BUY", subject, "tấn", Post("SELL", Trade(20, Tan), "Giấy kraft cuộn"), Units, "Cần mua giấy kraft cuộn");

        Assert.Equal(TradeConditions.NotMet, Assert.Single(measured, x => x.Code == Specifications.Code).Status);
        Assert.DoesNotContain(unmeasured, x => x.Code == Specifications.Code);
    }
}
