using BizConnect.B2BNetworking.Application.Matching;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class PostMatchingTests
{
    [Fact]
    public void PublishedPostContentAndDirectionAffectCandidateProjectionAndRefreshFingerprint()
    {
        var company = new MatchingCompany(Guid.NewGuid(), "ERP company", "Software", 1, [], []);
        var post = new MatchingPost(Guid.NewGuid(), "SELL", "ERP for factories", "Manufacturing inventory");
        var enriched = company with { Posts = [post] };
        Assert.Contains("SELL: ERP for factories", MatchingText.Post(enriched, post));
        Assert.EndsWith("Manufacturing inventory", MatchingText.Post(enriched, post));
        Assert.NotEqual(MatchingText.ProfileVersion(company), MatchingText.ProfileVersion(enriched));
        Assert.NotEqual(MatchingText.CandidateSetVersion([company], []), MatchingText.CandidateSetVersion([enriched], []));
        Assert.NotEqual(MatchingText.ProfileVersion(enriched), MatchingText.ProfileVersion(enriched with { Posts = [post with { Direction = "BUY" }] }));
    }

    [Theory]
    [InlineData("BUY")]
    [InlineData("SELL")]
    public void RecommendationQueryContainsTheBusinessPostAndItsDirection(string direction)
    {
        var subject = new MatchingSubject("NEED", Guid.NewGuid(), "ERP", "Inventory", direction);
        Assert.Equal($"ERP\n{direction}\nInventory", MatchingText.Query(subject));
    }
}
