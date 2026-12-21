using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Matching.Commands.ExplainRecommendation;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching.Commands.ExplainRecommendation;

/// <summary>
/// AI explanations are only available for a stored, verified recommendation with a related post. The handler
/// rejects invalid requests, unavailable basic rankings, unknown recommendations and unreadable needs, then forwards
/// the exact stored post identity and client request id to the AI client.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ExplainRecommendationCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();
    private readonly Guid _requestId = Guid.NewGuid();

    private void StoreRecommendation(string scoreKind, string candidateSetVersion, long? matchedVersion = null)
    {
        var post = _w.Partner.Posts!.Single();
        _w.Store.Set = new(null, null, TestData.T0,
            [new RecommendedCompany(_w.Partner.CompanyId, 0.8, _w.Partner.SourceVersion, scoreKind, post.BusinessNeedId,
                matchedVersion ?? post.SourceVersion)],
            _w.Need.Version, candidateSetVersion);
    }

    private Task<RecommendationExplanationView> Explain(Guid recommendedCompanyId, Guid? requestId = null,
        Guid? need = null, Guid? tenant = null) =>
        new ExplainRecommendationCommandHandler(_w.Builder(), _w.Recommendations(), _w.Ai, _w.Limits)
            .Handle(new ExplainRecommendationCommand(tenant ?? _w.Tenant, _w.Owner, need ?? _w.Need.BusinessNeedId,
                recommendedCompanyId, requestId ?? _requestId), default);

    [Trait("Type", "A")]
    [Fact]
    public async Task StoredBasicKeywordRecommendationCannotBeExplainedByAi()
    {
        StoreRecommendation(BasicMatching.ScoreKind, MatchingText.BasicVersionPrefix + "current");

        await Expect.Failure(() => Explain(_w.Partner.CompanyId), "AI_EXPLANATION_UNAVAILABLE", 503);

        Assert.Equal(0, _w.Ai.ExplanationCalls);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ExplanationUsesExactStoredPostVersionAndRequestId()
    {
        StoreRecommendation("LEXICAL_FTS", MatchingText.RecommendationVersionPrefix + "current");
        var post = _w.Partner.Posts!.Single();

        var result = await Explain(_w.Partner.CompanyId);

        Assert.Equal(_w.Ai.Explanation, result);
        Assert.Equal(1, _w.Ai.ExplanationCalls);
        Assert.Equal((post.BusinessNeedId, (long?)post.SourceVersion, (Guid?)_requestId),
            (_w.Ai.ExplainedPostId, _w.Ai.ExplainedPostVersion, _w.Ai.ExplainRequestId));
        Assert.Equal(0, _w.Ai.Calls);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AiExplanationFailureIsPropagated()
    {
        StoreRecommendation("LEXICAL_FTS", MatchingText.RecommendationVersionPrefix + "current");
        _w.Ai.ExplainFailure = new RequestFailure(504, "AI_MATCHING_TIMEOUT");

        await Expect.Failure(() => Explain(_w.Partner.CompanyId), "AI_MATCHING_TIMEOUT", 504);

        Assert.Equal(1, _w.Ai.ExplanationCalls);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonOwnerCannotRequestExplanation()
    {
        _w.Actor = TestActor.Owner(Guid.NewGuid());

        await Expect.Failure(() => Explain(_w.Partner.CompanyId), "BUSINESS_NEED_OWNER_REQUIRED", 403);

        Assert.Equal(0, _w.Store.NeedSetReads);
        Assert.Equal(0, _w.Ai.ExplanationCalls);
    }
}
