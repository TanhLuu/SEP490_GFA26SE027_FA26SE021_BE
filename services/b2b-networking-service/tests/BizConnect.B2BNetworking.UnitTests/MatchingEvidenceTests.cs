using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class MatchingEvidenceTests
{
    [Fact] public void MissingTotalQuantitiesNeverProveComparablePrices()
    {
        var conditions = TradeConditions.Evaluate("BUY", new(Price: 1000000), null,
            new(Guid.NewGuid(), "SELL", "Sản phẩm", "", new(Price: 500000)));
        Assert.Equal("UNKNOWN", conditions.Single(x => x.Code == "PRICE").Status);
    }

    [Fact] public void UnitOfferCanBeCalculatedForKnownBuyQuantityWithoutInventingUnitConversions()
    {
        var unit = Guid.NewGuid();
        var buy = new BusinessNeedTradeDetails(Price: 1000000, Quantity: 100, UnitId: unit);
        var sell = new MatchingPost(Guid.NewGuid(), "SELL", "Hàng", "", new(Price: 8000, PriceBasis: "PER_UNIT", UnitId: unit), "thùng");
        Assert.Equal("MET", TradeConditions.Evaluate("BUY", buy, "thùng", sell).Single(x => x.Code == "PRICE").Status);
        Assert.Equal("UNKNOWN", TradeConditions.Evaluate("BUY", buy with { Quantity = null }, "thùng", sell).Single(x => x.Code == "PRICE").Status);
        Assert.Equal("UNKNOWN", TradeConditions.Evaluate("BUY", buy, "thùng", sell with { Trade = sell.Trade! with { UnitId = Guid.NewGuid() } }).Single(x => x.Code == "PRICE").Status);
    }

    [Fact] public void ExactWinningPostDrivesConditionsAndChangedPostsAreRemoved()
    {
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid(); var unit = Guid.NewGuid();
        var keywordPost = new MatchingPost(Guid.NewGuid(), "SELL", "Thùng giấy", "Thùng giấy", new(Price: 9000, PriceBasis: "PER_UNIT", UnitId: unit), "thùng", 2);
        var winningPost = new MatchingPost(Guid.NewGuid(), "SELL", "Bao bì carton", "", new(Price: 7000, PriceBasis: "PER_UNIT", UnitId: unit), "thùng", 3);
        var member = new MatchingCompany(company, "Đối tác", "", 1, [], [keywordPost, winningPost]);
        var subject = new MatchingSubject("NEED", Guid.NewGuid(), "Thùng giấy", "", "BUY", 1,
            new(Price: 8000, PriceBasis: "PER_UNIT", UnitId: unit), "thùng");
        var context = new MatchingContext(tenant, subject, 10, [member]);
        var result = new AiMatchingResult(tenant, "NEED", subject.SubjectId,
            [new(company, 1, 0.8, MatchedPostId: winningPost.BusinessNeedId, MatchedPostVersion: 3)]);
        var item = Assert.Single(MatchingResponseValidation.Validate(context, context, result).Items);
        Assert.Equal(winningPost.BusinessNeedId, item.RelatedPost!.BusinessNeedId);
        Assert.Equal("MET", item.Conditions!.Single(x => x.Code == "PRICE").Status);
        var changed = context with { Candidates = [member with { Posts = [keywordPost, winningPost with { SourceVersion = 4 }] }] };
        Assert.Equal("RECOMMENDATION_CHANGED", Assert.Throws<BizConnect.B2BNetworking.Application.RequestFailure>(
            () => MatchingResponseValidation.Validate(context, changed, result)).Code);
        Assert.Throws<BizConnect.B2BNetworking.Application.RequestFailure>(() => MatchingResponseValidation.Validate(
            context, context with { Subject = subject with { SubjectVersion = 2 } }, result));
    }

    [Fact] public void MatchingKeepsLongPostTailsAndNeverUsesDeliveryLocation()
    {
        var post = new MatchingPost(Guid.NewGuid(), "SELL", "Hàng", new string('a', 3900) + "CUOI_BAI", new(Location: "SECRET_LOCATION"));
        var company = new MatchingCompany(Guid.NewGuid(), "Công ty", "Giới thiệu", 1, [], [post]);
        Assert.EndsWith("CUOI_BAI", MatchingText.Post(company, post));
        Assert.DoesNotContain("SECRET_LOCATION", MatchingText.Post(company, post));
        Assert.DoesNotContain("SECRET_LOCATION", MatchingText.Query(new("NEED", Guid.NewGuid(), "Mua", "", "BUY", Trade: post.Trade)));
        Assert.NotEqual(MatchingText.ProfileVersion(company), MatchingText.ProfileVersion(company with { Posts = [post with { SourceVersion = 2 }] }));
    }
}
