using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.SweepRecommendations;

public sealed record SweepRecommendationsCommand : ICommand<SweepRecommendationsResult>, ISystemRequest;

public sealed record SweepRecommendationsResult(int Created, int MarkedDirty);
