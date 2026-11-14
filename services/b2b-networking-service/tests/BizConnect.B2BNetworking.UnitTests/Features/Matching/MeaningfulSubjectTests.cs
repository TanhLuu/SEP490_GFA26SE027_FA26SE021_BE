using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

// FN-036-01 View recommended posts and partners
/// <summary>A post is ranked only when its own title and description say something; a category alone is not enough.</summary>
public sealed class MeaningfulSubjectTests
{
    private static MatchingSubject Subject(string title, string description) =>
        new("NEED", Guid.NewGuid(), title, description, "BUY", CategoryName: "Máy móc thiết bị", ParentCategoryName: "Cơ khí và máy móc");

    [Fact, UnitCase("FN-036-01", "UTCID21", "B", Pre = "BUY post in category Máy móc thiết bị", Input = "Title '123', description '123'; title 'Máy'; title 'Cần mua máy'",
        Return = "Fewer than 3 meaningful words: not ranked (empty list); 3 words: ranked")]
    public void FN036_01_UTCID21_PostNeedsThreeMeaningfulWords()
    {
        Assert.False(MatchingText.Meaningful(Subject("123", "123")));
        Assert.False(MatchingText.Meaningful(Subject("Máy", "")));
        Assert.True(MatchingText.Meaningful(Subject("Cần mua máy", "")));
    }

    [Theory]
    [InlineData("123", "123")]
    [InlineData("1231312311", "SDFCGVHBJNKML,")]
    [InlineData("Máy", "")]
    public void Digits_consonant_runs_and_single_words_are_not_ranked(string title, string description) =>
        Assert.False(MatchingText.Meaningful(Subject(title, description)));

    [Theory]
    [InlineData("Cần mua máy đóng gói", "")]
    [InlineData("Túi kraft", "Quai xoắn in logo")]
    // Decomposed Vietnamese marks (as some keyboards send them) still read as whole words.
    public void Short_real_posts_are_ranked(string title, string description) =>
        Assert.True(MatchingText.Meaningful(Subject(title.Normalize(System.Text.NormalizationForm.FormD), description)));
}
