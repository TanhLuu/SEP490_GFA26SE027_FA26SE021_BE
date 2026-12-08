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
}
