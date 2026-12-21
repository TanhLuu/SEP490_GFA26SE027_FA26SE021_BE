using BizConnect.B2BNetworking.Application.Features.Matching;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

public sealed class MatchingRankingTests
{
    [Fact]
    public void LongBackgroundDoesNotHideAnAvailableWholesaleOffer()
    {
        const string title = "Màng bọc thực phẩm";
        var subject = new MatchingSubject("NEED", Guid.NewGuid(), title,
            string.Join(" ", Enumerable.Range(1, 200).Select(n => $"Kho vận khu vực {n}")), "BUY");
        MatchingCompany Seller(string description) => new(Guid.NewGuid(), "Partner", "", 1, [],
            [new MatchingPost(Guid.NewGuid(), "SELL", title, description)]);
        var available = Seller("Không bán lẻ. Chỉ nhận đơn sỉ.");
        var withdrawn = Seller("Đã ngừng bán màng bọc thực phẩm.");
        var context = new MatchingContext(Guid.NewGuid(), subject, 10, [withdrawn, available]);

        var result = BasicMatching.Rank(context);

        Assert.Equal(available.CompanyId, Assert.Single(result.Items).CompanyId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EvaluateTradeBeforeSelectingOnePostPerPartnerAndTopK(bool samePartner)
    {
        const string title = "Máy hút bụi";
        var unit = Guid.NewGuid();
        var subject = new MatchingSubject("NEED", Guid.NewGuid(), title, "", "BUY", Trade: new(Quantity: 1, UnitId: unit, Price: 100));
        var expensive = new MatchingPost(Guid.NewGuid(), "SELL", title, "", new(Quantity: 1, UnitId: unit, Price: 150));
        var affordable = new MatchingPost(Guid.NewGuid(), "SELL", "Máy hút bụi công nghiệp", "", new(Quantity: 1, UnitId: unit, Price: 90));
        MatchingCompany Seller(params MatchingPost[] posts) => new(Guid.NewGuid(), "Partner", "", 1, [], posts);
        MatchingCompany[] sellers = samePartner ? [Seller(expensive, affordable)] : [Seller(expensive), Seller(affordable)];

        var result = BasicMatching.Rank(new MatchingContext(Guid.NewGuid(), subject, 1, sellers));

        Assert.Equal(affordable.BusinessNeedId, Assert.Single(result.Items).MatchedPostId);
    }

    [Fact]
    public void PluralEnglishNounKeepsTheModifierAndRejectsDifferentEquipment()
    {
        var subject = new MatchingSubject("NEED", Guid.NewGuid(), "Máy bơm màng", "", "BUY");
        MatchingCompany Seller(string name) => new(Guid.NewGuid(), "Partner", "", 1, [],
            [new MatchingPost(Guid.NewGuid(), "SELL", name, "")]);
        var wanted = Seller("Diaphragm pumps");
        var context = new MatchingContext(Guid.NewGuid(), subject, 10, [Seller("Centrifugal pumps"), wanted]);

        Assert.Equal(wanted.CompanyId, Assert.Single(BasicMatching.Rank(context).Items).CompanyId);
    }

    [Fact]
    public void ConfirmedPriceAndTimeBeatUnknownOrConflictingOffers()
    {
        var offers = new[]
        {
            (Score: .99, Price: "MET", Time: "NOT_MET"),
            (Score: .98, Price: "NOT_MET", Time: "MET"),
            (Score: .91, Price: "UNKNOWN", Time: "MET"),
            (Score: .70, Price: "MET", Time: "MET"),
        };

        var ordered = TradeFit.Order(offers, x => x.Score,
            x => [new("PRICE", x.Price, ""), new("TIME", x.Time, "")], false);

        Assert.Equal(.70, ordered[0].Score);
        Assert.Equal(.91, ordered[1].Score);
    }
}
