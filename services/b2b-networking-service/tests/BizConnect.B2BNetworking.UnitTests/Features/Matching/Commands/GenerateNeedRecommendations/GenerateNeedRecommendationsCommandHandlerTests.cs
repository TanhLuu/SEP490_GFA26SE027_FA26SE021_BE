using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Matching.Commands.GenerateNeedRecommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching.Commands.GenerateNeedRecommendations;

/// <summary>
/// An owner's interactive matching request ranks eligible association partners for one effective post. The handler
/// validates TopK and ownership/scope, filters excluded or wrong-direction candidates, validates the AI answer,
/// falls back to deterministic basic ranking only when appropriate, stores up to MaxTopK and returns the requested TopK.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GenerateNeedRecommendationsCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private AiCompanyRecommendation Recommend(MatchingCompany company, int rank, double score = 0.8)
    {
        var post = company.Posts!.First(x => x.Direction == "SELL");
        return new AiCompanyRecommendation(company.CompanyId, rank, score, ScoreKind: "LEXICAL_FTS",
            MatchedPostId: post.BusinessNeedId, MatchedPostVersion: post.SourceVersion);
    }

    private Task<RecommendationsView> Generate(Guid? need = null, Guid? tenant = null, int? topK = null, Guid? company = null) =>
        new GenerateNeedRecommendationsCommandHandler(_w.Builder(), _w.Limits, _w.Matching())
            .Handle(new(company ?? _w.Owner, need ?? _w.Need.BusinessNeedId, tenant ?? _w.Tenant, topK), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerRunsMatchingAndStoresVerifiedList()
    {
        var post = _w.Partner.Posts!.Single();
        _w.Ai.Result = new AiMatchingResult(_w.Tenant, "NEED", _w.Need.BusinessNeedId,
            [Recommend(_w.Partner, 1, 0.9)]);

        var view = await Generate();

        Assert.Equal((_w.Tenant, "NEED", _w.Need.BusinessNeedId, "DETERMINISTIC_LEXICAL", "AVAILABLE"),
            (view.TenantId, view.SubjectType, view.SubjectId, view.RankingMethod, view.ExplanationStatus));
        var item = Assert.Single(view.Items);
        Assert.Equal((_w.Partner.CompanyId, 1, 0.9, "LEXICAL_FTS", (Guid?)post.BusinessNeedId),
            (item.CompanyId, item.Rank, item.LexicalScore, item.ScoreKind, item.RelatedPost?.BusinessNeedId));
        Assert.Equal(1, _w.Ai.Calls);
        Assert.Equal(_w.Limits.MaxTopK, _w.Ai.LastContext!.TopK);
        var key = Assert.Single(_w.Store.Saved);
        Assert.Equal(new RecommendationKey(RecommendationKey.Need, _w.Need.BusinessNeedId, _w.Tenant), key);
        Assert.Equal(MatchingText.CandidateSetVersion([_w.Partner], []), Assert.Single(_w.Store.SavedDetails).CandidateSetVersion);
        Assert.Equal(1, Assert.Single(_w.Store.SavedItemCounts));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RequestedTopKLimitsResponseWhileListKeepsMaxTopK()
    {
        var other = new MatchingCompany(Guid.NewGuid(), "Công ty khác", "", 1, [],
            [new(Guid.NewGuid(), "SELL", "Bán thùng carton", "", SourceVersion: 3)]);
        _w.ExtraCandidates.Add(other);
        _w.Ai.Result = new AiMatchingResult(_w.Tenant, "NEED", _w.Need.BusinessNeedId,
            [Recommend(_w.Partner, 1, 0.9), Recommend(other, 2, 0.8)]);

        var view = await Generate(topK: 1);

        Assert.Equal(_w.Partner.CompanyId, Assert.Single(view.Items).CompanyId);
        Assert.Equal(2, Assert.Single(_w.Store.SavedItemCounts));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonOwnerCannotGenerateForCompany()
    {
        _w.Actor = TestActor.Owner(Guid.NewGuid());

        await Expect.Failure(() => Generate(), "BUSINESS_NEED_OWNER_REQUIRED", 403);

        Assert.Equal(0, _w.Ai.Calls);
        Assert.Empty(_w.Store.Saved);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task SameDirectionCandidatesAreExcludedFromRanking()
    {
        var buyer = new MatchingCompany(Guid.NewGuid(), "Công ty mua", "", 1, [],
            [new(Guid.NewGuid(), "BUY", "Cần mua thùng carton", "", SourceVersion: 1)]);
        _w.ExtraCandidates.Add(buyer);

        await Generate();

        Assert.Equal(new[] { _w.Partner.CompanyId }, _w.Ai.LastContext!.Candidates.Select(x => x.CompanyId));
        Assert.Equal(new[] { buyer.CompanyId }, _w.Ai.LastContext.ExcludedCompanies.Select(x => x.CompanyId));
        Assert.Equal(1, _w.Ai.Calls);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ExcludedPartnersAreNeverOfferedOrStored()
    {
        _w.Excluded.Add(_w.Partner.CompanyId);
        _w.Ai.Result = new AiMatchingResult(_w.Tenant, "NEED", _w.Need.BusinessNeedId,
            [Recommend(_w.Partner, 1)]);

        var view = await Generate();

        Assert.Empty(_w.Ai.LastContext!.Candidates);
        Assert.Empty(view.Items);
        Assert.Equal(1, _w.Ai.Calls);
        Assert.Equal(0, Assert.Single(_w.Store.SavedItemCounts));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AiServiceFailureFallsBackToBasicRanking()
    {
        _w.Ai.Failure = new RequestFailure(503, "AI_MATCHING_UNAVAILABLE");

        var view = await Generate();

        Assert.Equal(BasicMatching.RankingMethod, view.RankingMethod);
        var item = Assert.Single(view.Items);
        Assert.Equal((_w.Partner.CompanyId, BasicMatching.ScoreKind, 1), (item.CompanyId, item.ScoreKind, item.Rank));
        Assert.InRange(item.LexicalScore, BasicMatching.MinScore, 1);
        Assert.StartsWith(MatchingText.BasicVersionPrefix, Assert.Single(_w.Store.SavedDetails).CandidateSetVersion);
        Assert.Equal(1, _w.Ai.Calls);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task InvalidAiAnswerFallsBackToBasicRanking()
    {
        _w.Ai.Result = new AiMatchingResult(_w.Tenant, "NEED", _w.Need.BusinessNeedId,
            [new AiCompanyRecommendation(_w.Partner.CompanyId, 1, double.NaN)]);

        var view = await Generate();

        Assert.Equal(BasicMatching.RankingMethod, view.RankingMethod);
        Assert.Equal(BasicMatching.ScoreKind, Assert.Single(view.Items).ScoreKind);
        Assert.Equal(1, _w.Ai.Calls);
        Assert.Single(_w.Store.Saved);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AiRecommendationForUnknownCandidateIsDropped()
    {
        _w.Ai.Result = new AiMatchingResult(_w.Tenant, "NEED", _w.Need.BusinessNeedId,
            [new AiCompanyRecommendation(Guid.NewGuid(), 1, 0.9, ScoreKind: "LEXICAL_FTS",
                MatchedPostId: Guid.NewGuid(), MatchedPostVersion: 1)]);

        var view = await Generate();

        Assert.Empty(view.Items);
        Assert.Equal(0, Assert.Single(_w.Store.SavedItemCounts));
    }
}
