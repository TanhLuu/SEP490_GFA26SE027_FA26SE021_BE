using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

public sealed class MatchingCategoryTests
{
    [Fact, UnitCase("FN-036-01", "UTCID55", "N", Pre = "Categorized BUY and SELL posts", Input = "Build matching text", Return = "Group and leaf labels included", Exception = "None", Log = "None")]
    public void FN036_01_UTCID55_TextIncludesCategoryPath()
    {
        var company = new MatchingCompany(Guid.NewGuid(), "Supplier", "Coffee supplier", 1, []);
        var post = new MatchingPost(Guid.NewGuid(), "SELL", "Coffee", "Roasted", CategoryCode: "FOOD_COFFEE", CategoryName: "Cà phê", ParentCategoryName: "Nông sản");
        Assert.Contains("Danh mục: Nông sản › Cà phê", MatchingText.Post(company, post));
        var subject = new MatchingSubject("NEED", Guid.NewGuid(), "Coffee", "Buy", "BUY", CategoryCode: "FOOD_COFFEE", CategoryName: "Cà phê", ParentCategoryName: "Nông sản");
        Assert.Contains("Danh mục: Nông sản › Cà phê", MatchingText.Query(subject));
    }
    [Fact, UnitCase("FN-036-01", "UTCID56", "N", Pre = "Post text/version unchanged", Input = "Change only category code", Return = "Candidate profile version changes for reindexing", Exception = "None", Log = "None")]
    public void FN036_01_UTCID56_CategoryCodeChangesProfileVersion()
    {
        var post = new MatchingPost(Guid.NewGuid(), "SELL", "Goods", "Fast delivery", CategoryCode: "FOOD_COFFEE");
        var company = new MatchingCompany(Guid.NewGuid(), "Supplier", "", 1, [], [post]);
        Assert.NotEqual(MatchingText.ProfileVersion(company), MatchingText.ProfileVersion(company with { Posts = [post with { CategoryCode = "FOOD_GRAIN" }] }));
    }
}
