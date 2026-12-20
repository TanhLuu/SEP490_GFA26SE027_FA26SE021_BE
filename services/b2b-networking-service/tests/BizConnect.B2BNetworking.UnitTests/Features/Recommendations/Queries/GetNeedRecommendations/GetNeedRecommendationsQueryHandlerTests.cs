using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendations;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Queries.GetNeedRecommendations;

/// <summary>
/// Reads the stored partner list for an owner's effective need without calling the AI Service. The handler validates
/// TopK and need readability, hides stale or unverified evidence, drops ineligible or dismissed partners, labels basic
/// lists, binds latest feedback and preserves the requesting top K limit.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetNeedRecommendationsQueryHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private MatchingCompany OtherCompany()
    {
        var company = new MatchingCompany(Guid.NewGuid(), "Công ty khác", "", 3, [],
            [new(Guid.NewGuid(), "SELL", "Bán bao bì", "", SourceVersion: 3)]);
        _w.ExtraCandidates.Add(company);
        return company;
    }

    private static RecommendedCompany Item(MatchingCompany company, double score = 0.8, string scoreKind = "LEXICAL_FTS",
        long? matchedVersion = null)
    {
        var post = company.Posts!.First(x => x.Direction == "SELL");
        return new(company.CompanyId, score, company.SourceVersion, scoreKind, post.BusinessNeedId,
            matchedVersion ?? post.SourceVersion);
    }

    private void Store(string? candidateVersion, DateTimeOffset? generatedAt, IReadOnlyList<RecommendedCompany> items,
        DateTimeOffset? dirtySince = null, string? lastError = null, long? subjectVersion = null)
    {
        _w.Store.Set = new(dirtySince, lastError, generatedAt, items, subjectVersion ?? _w.Need.Version, candidateVersion);
    }

    private Task<StoredRecommendationsView> Get(int? topK = null, Guid? need = null, Guid? tenant = null) =>
        new GetNeedRecommendationsQueryHandler(_w.Builder(), _w.Limits, _w.Recommendations())
            .Handle(new(_w.Owner, need ?? _w.Need.BusinessNeedId, tenant ?? _w.Tenant, topK), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task VerifiedListReturnsRankedItemsWithNewAndSeenFeedback()
    {
        var other = OtherCompany();
        Store(MatchingText.RecommendationVersionPrefix + "current", TestData.T0,
            [Item(_w.Partner, 0.8), Item(other, 0.7)]);
        _w.Store.FeedbackStates[_w.Partner.CompanyId] = new(TestData.T0.AddDays(-1), TestData.T0);
        _w.Store.FeedbackStates[other.CompanyId] = new(TestData.T0.AddHours(-1), null);

        var view = await Get();

        Assert.Equal((RecommendationActions.Method, "READY", false), (view.RankingMethod, view.Status, view.Refreshing));
        Assert.Collection(view.Items,
            first =>
            {
                Assert.Equal((_w.Partner.CompanyId, 1, 0.8, false, TestData.T0.AddDays(-1)),
                    (first.CompanyId, first.Rank, first.LexicalScore, first.IsNew, first.FirstRecommendedAt));
                Assert.Equal(_w.Partner.Posts!.Single().BusinessNeedId, first.RelatedPost?.BusinessNeedId);
            },
            second =>
            {
                Assert.Equal((other.CompanyId, 2, 0.7, true, TestData.T0.AddHours(-1)),
                    (second.CompanyId, second.Rank, second.LexicalScore, second.IsNew, second.FirstRecommendedAt));
            });
        Assert.Equal(0, _w.Ai.Calls);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task DismissedPartnerIsHidden()
    {
        Store(MatchingText.RecommendationVersionPrefix + "current", TestData.T0, [Item(_w.Partner)]);
        _w.Store.FeedbackStates[_w.Partner.CompanyId] = new(TestData.T0, null, TestData.T0);

        var view = await Get();

        Assert.Empty(view.Items);
        Assert.Equal(("READY", false), (view.Status, view.Refreshing));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task IneligibleOrRemovedPartnerIsDropped()
    {
        var other = OtherCompany();
        Store(MatchingText.RecommendationVersionPrefix + "current", TestData.T0, [Item(_w.Partner, 0.8), Item(other, 0.7)]);
        _w.IneligibleCandidates.Add(_w.Partner.CompanyId);

        var view = await Get();

        Assert.Equal(other.CompanyId, Assert.Single(view.Items).CompanyId);
        Assert.Equal(("READY", false), (view.Status, view.Refreshing));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StalePostEvidenceHidesItemsAndMarksPending()
    {
        Store(MatchingText.RecommendationVersionPrefix + "current", TestData.T0, [Item(_w.Partner, matchedVersion: 1)]);

        var view = await Get();

        Assert.Empty(view.Items);
        Assert.Equal(("PENDING", true, (SupplyPlanView?)null), (view.Status, view.Refreshing, view.SupplyPlan));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task TopKIsValidatedAndLimitsReturnedItems()
    {
        var other = OtherCompany();
        Store(MatchingText.RecommendationVersionPrefix + "current", TestData.T0, [Item(_w.Partner, 0.8), Item(other, 0.7)]);

        Assert.Equal(_w.Partner.CompanyId, Assert.Single((await Get(topK: 1)).Items).CompanyId);
        Assert.Equal(2, (await Get(topK: 5)).Items.Count);
        var reads = _w.Store.NeedSetReads;

        await Expect.Failure(() => Get(topK: 0), "INVALID_MATCHING_TOP_K", 400);
        await Expect.Failure(() => Get(topK: 21), "INVALID_MATCHING_TOP_K", 400);
        Assert.Equal(reads, _w.Store.NeedSetReads);
    }
}
