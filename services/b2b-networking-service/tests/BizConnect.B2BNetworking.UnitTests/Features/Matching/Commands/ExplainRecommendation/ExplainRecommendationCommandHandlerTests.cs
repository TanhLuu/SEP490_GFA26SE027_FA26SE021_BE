using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Matching.Commands.ExplainRecommendation;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Matching.Commands.ExplainRecommendation;
/// <summary>Checks applied to the AI matching answer before partners are shown.</summary>
public sealed class ExplainRecommendationCommandHandlerTests
{
    private static readonly Guid Subject = Guid.NewGuid(), Partner = Guid.NewGuid(), PartnerPost = Guid.NewGuid();
    private readonly Guid _tenant = Guid.NewGuid();

    [Fact]
    public Task RequestIdIsRequired() => Expect.Failure(
        () => new ExplainRecommendationCommandHandler(null!, null!, null!, new MatchingLimits())
            .Handle(new ExplainRecommendationCommand(_tenant, Guid.NewGuid(), Subject, Partner, Guid.Empty), default),
        "AI_EXPLANATION_INVALID_REQUEST");

    [Fact]
    public Task RecommendedCompanyIsRequired() => Expect.Failure(
        () => new ExplainRecommendationCommandHandler(null!, null!, null!, new MatchingLimits())
            .Handle(new ExplainRecommendationCommand(_tenant, Guid.NewGuid(), Subject, Guid.Empty, Guid.NewGuid()), default),
        "AI_EXPLANATION_INVALID_REQUEST");

    [Fact]
    public Task BothRecommendedCompanyAndRequestIdEmptyIsRejected() => Expect.Failure(
        () => new ExplainRecommendationCommandHandler(null!, null!, null!, new MatchingLimits())
            .Handle(new ExplainRecommendationCommand(_tenant, Guid.NewGuid(), Subject, Guid.Empty, Guid.Empty), default),
        "AI_EXPLANATION_INVALID_REQUEST");

    [Fact]
    public async Task BasicKeywordRecommendationCannotRequestAnAiExplanation()
    {
        var world = new RecommendationWorld();
        var post = world.Partner.Posts!.Single();
        world.Store.Set = new(null, null, TestData.T0,
            [new(world.Partner.CompanyId, .8, world.Partner.SourceVersion, BasicMatching.ScoreKind, post.BusinessNeedId, post.SourceVersion)],
            world.Need.Version, MatchingText.BasicVersionPrefix + "current");
        var handler = new ExplainRecommendationCommandHandler(world.Builder(), world.Recommendations(), world.Ai, world.Limits);

        await Expect.Failure(() => handler.Handle(new(world.Tenant, world.Owner, world.Need.BusinessNeedId, world.Partner.CompanyId, Guid.NewGuid()), default),
            "AI_EXPLANATION_UNAVAILABLE");
        Assert.Equal(0, world.Ai.ExplanationCalls);
    }

    [Fact]
    public async Task ExplanationUsesTheExactStoredPostAndVersion()
    {
        var world = new RecommendationWorld();
        var post = world.Partner.Posts!.Single();
        world.Store.Set = new(null, null, TestData.T0,
            [new(world.Partner.CompanyId, .8, world.Partner.SourceVersion, "LEXICAL_FTS", post.BusinessNeedId, post.SourceVersion)],
            world.Need.Version, MatchingText.RecommendationVersionPrefix + "current");
        var handler = new ExplainRecommendationCommandHandler(world.Builder(), world.Recommendations(), world.Ai, world.Limits);

        var result = await handler.Handle(new(world.Tenant, world.Owner, world.Need.BusinessNeedId, world.Partner.CompanyId, Guid.NewGuid()), default);

        Assert.Equal("Bài đối ứng đã được kiểm tra.", result.ExplanationText);
        Assert.Equal((post.BusinessNeedId, (long?)post.SourceVersion), (world.Ai.ExplainedPostId, world.Ai.ExplainedPostVersion));
    }
}
