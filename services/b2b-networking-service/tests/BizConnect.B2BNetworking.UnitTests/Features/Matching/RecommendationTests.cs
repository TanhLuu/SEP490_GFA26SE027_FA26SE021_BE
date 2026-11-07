using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Matching.Commands.ExplainRecommendation;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching;

/// <summary>Checks applied to the AI matching answer before partners are shown.</summary>
public sealed class RecommendationTests
{
    private static readonly Guid Subject = Guid.NewGuid(), Partner = Guid.NewGuid(), PartnerPost = Guid.NewGuid();
    private readonly Guid _tenant = Guid.NewGuid();

    private MatchingContext Context(long subjectVersion = 1) => new(_tenant,
        new MatchingSubject("BUSINESS_NEED", Subject, "Cần mua thùng carton", "500 thùng", "BUY", subjectVersion), 10,
        [new MatchingCompany(Partner, "Bao Bì Minh Phát", "Sản xuất bao bì", 3, [], [new MatchingPost(PartnerPost, "SELL", "Bán thùng carton", "Giá sỉ", SourceVersion: 2)])]);

    private AiMatchingResult Result(params AiCompanyRecommendation[] items) => new(_tenant, "BUSINESS_NEED", Subject, items);

    // FN-036-01 View recommended posts and partners
    [Fact, UnitCase("FN-036-01", "UTCID01", "N", Pre = "BUY post; partner has a matching SELL post", Input = "AI: partner rank 1, cosine 0.82",
        Return = "1 recommendation with the related SELL post; ranked by semantic embedding")]
    public void FN036_01_UTCID01_ValidAnswerIsShown()
    {
        var view = MatchingResponseValidation.Validate(Context(), Context(),
            Result(new AiCompanyRecommendation(Partner, 1, 0.82, ScoreKind: "EMBEDDING_COSINE", MatchedPostId: PartnerPost, MatchedPostVersion: 2)));

        Assert.Equal("SEMANTIC_EMBEDDING", view.RankingMethod);
        Assert.Equal(PartnerPost, Assert.Single(view.Items).RelatedPost!.BusinessNeedId);
    }

    [Fact, UnitCase("FN-036-01", "UTCID02", "A", Pre = "AI answer", Input = "two partners with the same rank", Return = "Rejected", Exception = "RequestFailure 502 AI_MATCHING_INVALID_RESPONSE")]
    public void FN036_01_UTCID02_DuplicateRankIsRejected() => Assert.Equal("AI_MATCHING_INVALID_RESPONSE", Assert.Throws<RequestFailure>(() =>
        MatchingResponseValidation.Validate(Context(), Context(), Result(new AiCompanyRecommendation(Partner, 1, 0.5), new AiCompanyRecommendation(Guid.NewGuid(), 1, 0.4)))).Code);

    [Fact, UnitCase("FN-036-01", "UTCID03", "A", Pre = "Post edited while matching (version 1 -> 2)", Input = "AI answer for version 1", Return = "Rejected",
        Exception = "RequestFailure 409 RECOMMENDATION_CHANGED")]
    public void FN036_01_UTCID03_EditedPostDiscardsAnswer() => Assert.Equal("RECOMMENDATION_CHANGED", Assert.Throws<RequestFailure>(() =>
        MatchingResponseValidation.Validate(Context(), Context(2), Result(new AiCompanyRecommendation(Partner, 1, 0.5, MatchedPostId: PartnerPost, MatchedPostVersion: 2)))).Code);

    [Fact, UnitCase("FN-036-01", "UTCID04", "B", Pre = "Default 10 partners, max 20", Input = "topK = none / 20 / 21", Return = "10 and 20 accepted; 21 rejected",
        Exception = "RequestFailure 400 INVALID_MATCHING_TOP_K (21)")]
    public void FN036_01_UTCID04_TopKLimit()
    {
        var limits = new MatchingLimits();

        Assert.Equal(10, limits.TopK(null));
        Assert.Equal(20, limits.TopK(20));
        Assert.Equal("INVALID_MATCHING_TOP_K", Assert.Throws<RequestFailure>(() => limits.TopK(21)).Code);
    }

    // FN-036-02 View match explanation
    [Fact, UnitCase("FN-036-02", "UTCID01", "N", Pre = "AI gives an explanation text", Input = "lexical answer score 3.5 with explanation",
        Return = "Explanation shown but not used for ranking")]
    public void FN036_02_UTCID01_ExplanationDoesNotRank()
    {
        var view = MatchingResponseValidation.Validate(Context(), Context(),
            Result(new AiCompanyRecommendation(Partner, 1, 3.5, "Hai bên cùng ngành bao bì", MatchedPostId: PartnerPost, MatchedPostVersion: 2)));

        Assert.Equal("DETERMINISTIC_LEXICAL", view.RankingMethod);
        Assert.Equal(3.5, Assert.Single(view.Items).LexicalScore);
    }

    [Fact, UnitCase("FN-036-02", "UTCID02", "A", Pre = "Explanation request", Input = "empty request id", Return = "Refused before calling AI",
        Exception = "RequestFailure 400 AI_EXPLANATION_INVALID_REQUEST")]
    public Task FN036_02_UTCID02_RequestIdIsRequired() => Expect.Failure(
        () => new ExplainRecommendationCommandHandler(null!, null!, null!, new MatchingLimits())
            .Handle(new ExplainRecommendationCommand(_tenant, Guid.NewGuid(), Subject, Partner, Guid.Empty), default),
        "AI_EXPLANATION_INVALID_REQUEST");

    [Fact, UnitCase("FN-036-02", "UTCID03", "A", Pre = "AI answer", Input = "cosine score 1.2 (above 1)", Return = "Rejected", Exception = "RequestFailure 502")]
    public void FN036_02_UTCID03_CosineAboveOneIsRejected() => Assert.Equal(502, Assert.Throws<RequestFailure>(() =>
        MatchingResponseValidation.Validate(Context(), Context(), Result(new AiCompanyRecommendation(Partner, 1, 1.2, ScoreKind: "EMBEDDING_COSINE")))).Status);

    [Fact, UnitCase("FN-036-01", "UTCID53", "N", Pre = "BUY 500 thùng; partner SELL 300 thùng", Input = "valid AI answer, plan over the top 10",
        Return = "View carries a PARTIAL sourcing plan")]
    public void FN036_01_UTCID53_ValidatedViewCarriesSupplyPlan()
    {
        var unit = Guid.NewGuid();
        var trade = new BizConnect.B2BNetworking.Domain.Entities.BusinessNeedTradeDetails(Quantity: 500, UnitId: unit);
        var context = Context() with
        {
            Subject = Context().Subject with { Trade = trade, UnitName = "thùng" },
            Candidates = [new MatchingCompany(Partner, "Bao Bì Minh Phát", "Sản xuất bao bì", 3, [],
                [new MatchingPost(PartnerPost, "SELL", "Bán thùng carton", "Giá sỉ", trade with { Quantity = 300 }, "thùng", 2)])]
        };
        var view = MatchingResponseValidation.Validate(context, context,
            Result(new AiCompanyRecommendation(Partner, 1, 0.82, ScoreKind: "EMBEDDING_COSINE", MatchedPostId: PartnerPost, MatchedPostVersion: 2)), 10);

        Assert.Equal(("BUYER_SOURCING", "PARTIAL", 300m), (view.SupplyPlan!.Mode, view.SupplyPlan.Status, view.SupplyPlan.AllocatedQuantity));
    }

    [Fact, UnitCase("FN-036-01", "UTCID54", "B", Pre = "Caller asks for no plan", Input = "valid AI answer without plan size", Return = "View without plan (null)")]
    public void FN036_01_UTCID54_NoPlanWhenNotRequested() => Assert.Null(MatchingResponseValidation.Validate(Context(), Context(),
        Result(new AiCompanyRecommendation(Partner, 1, 0.82, MatchedPostId: PartnerPost, MatchedPostVersion: 2))).SupplyPlan);

    [Fact, UnitCase("FN-036-02", "UTCID04", "A", Pre = "AI answer", Input = "answer issued for another association", Return = "Rejected", Exception = "RequestFailure 502 AI_MATCHING_INVALID_RESPONSE")]
    public void FN036_02_UTCID04_AnswerForAnotherAssociationIsRejected() => Assert.Equal("AI_MATCHING_INVALID_RESPONSE", Assert.Throws<RequestFailure>(() =>
        MatchingResponseValidation.Validate(Context(), Context(), new AiMatchingResult(Guid.NewGuid(), "BUSINESS_NEED", Subject, [new AiCompanyRecommendation(Partner, 1, 0.5)]))).Code);
}
