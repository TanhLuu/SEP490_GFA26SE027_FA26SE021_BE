using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Domain.Entities;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>Partner ranking while the AI Service is unavailable.</summary>
public sealed class BasicMatchingTests
{
    private static readonly MatchingSubject Kraft = new("NEED", Guid.NewGuid(), "Cần mua giấy kraft cuộn 150gsm", "", "BUY",
        Trade: new BusinessNeedTradeDetails(Specification: "Định lượng 150gsm, khổ 1,4 m"));

    private static MatchingCompany Seller(string title, string? specification = null) =>
        new(Guid.NewGuid(), title, "", 1, [], [new MatchingPost(Guid.NewGuid(), "SELL", title, "",
            new BusinessNeedTradeDetails(Specification: specification), SourceVersion: 1)]);

    private static string[] Ranked(MatchingSubject subject, params MatchingCompany[] companies)
    {
        var result = BasicMatching.Rank(new MatchingContext(Guid.NewGuid(), subject, 10, companies));
        return result.Items.Select(x => companies.Single(c => c.CompanyId == x.CompanyId).DisplayName).ToArray();
    }

    [Fact]
    public void TheSubjectsOwnProductIsFoundEvenWhenMostPostsTradeIt()
    {
        // Before: "giấy kraft" in most posts counted as boilerplate, and nothing was recommended.
        var ranked = Ranked(Kraft, Seller("Giấy kraft cuộn 150gsm", "Định lượng 150gsm"), Seller("Cuộn giấy kraft nâu 150 g/m2"),
            Seller("Giấy kraft cuộn 120-200gsm"), Seller("Giấy kraft cuộn 80gsm"), Seller("Túi giấy kraft quai xoắn"));

        Assert.Contains("Giấy kraft cuộn 150gsm", ranked);
        Assert.Contains("Giấy kraft cuộn 120-200gsm", ranked);
    }

    [Fact]
    public void ASharedSpecificationNumberIsNotAProduct()
    {
        var ranked = Ranked(Kraft, Seller("Giấy couche 150gsm", "Định lượng 150gsm"), Seller("Thép tấm 150gsm"),
            Seller("Bột giấy tái chế"), Seller("Giấy kraft cuộn 150gsm"));

        Assert.Equal(["Giấy kraft cuộn 150gsm"], ranked);
    }

    [Fact]
    public void AnotherResinGradeIsNotOffered()
    {
        var resin = new MatchingSubject("NEED", Guid.NewGuid(), "Hạt nhựa PP nguyên sinh", "", "SELL");
        static MatchingCompany Buyer(string title) => new(Guid.NewGuid(), title, "", 1, [],
            [new MatchingPost(Guid.NewGuid(), "BUY", title, "", null, SourceVersion: 1)]);
        // Before: "hạt nhựa … nguyên sinh" made the HDPE buyer a strong keyword match.
        var ranked = Ranked(resin, Buyer("Cần mua hạt nhựa HDPE nguyên sinh"), Buyer("Cần mua hạt nhựa PP nguyên sinh"));

        Assert.Equal(["Cần mua hạt nhựa PP nguyên sinh"], ranked);
    }
}
