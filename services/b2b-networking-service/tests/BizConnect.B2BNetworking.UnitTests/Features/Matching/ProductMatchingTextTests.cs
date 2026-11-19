using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Domain.Entities;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

public sealed class ProductMatchingTextTests
{
    [Fact]
    public void Product_evidence_excludes_company_background_and_commercial_amounts()
    {
        var trade = new BusinessNeedTradeDetails { Specification = "Food-safe water based", Quantity = 9876, Price = 123456 };
        var post = new MatchingPost(Guid.NewGuid(), "SELL", "Printing ink", "Water based ink for packaging", trade);
        var text = MatchingText.Post(post);
        var query = MatchingText.Query(new("NEED", Guid.NewGuid(), "Printing ink", "Water based ink for packaging", "BUY", Trade: trade));

        foreach (var value in new[] { text, query })
        {
            Assert.Contains("Printing ink", value);
            Assert.Contains("Food-safe water based", value);
            Assert.DoesNotContain("Unrelated Company Background", value);
            Assert.DoesNotContain("Food supplier and logistics", value);
            Assert.DoesNotContain("9876", value);
            Assert.DoesNotContain("123456", value);
        }
    }

    [Fact]
    public void Product_revision_invalidates_old_lists_within_existing_column_limit()
    {
        var post = new MatchingPost(Guid.NewGuid(), "SELL", "Printing ink", "Water based", SourceVersion: 1);
        var company = new MatchingCompany(Guid.NewGuid(), "Ink maker", "", 1, [], [post]);
        var version = MatchingText.CandidateSetVersion([company], []);

        Assert.Equal(64, version.Length);
        Assert.StartsWith(MatchingText.RecommendationVersionPrefix, version);
        Assert.Equal(version, MatchingText.CandidateSetVersion([company], []));
        Assert.NotEqual(version, MatchingText.CandidateSetVersion([company with { Posts = [post with { Title = "Adhesive" }] }], []));
    }
}
