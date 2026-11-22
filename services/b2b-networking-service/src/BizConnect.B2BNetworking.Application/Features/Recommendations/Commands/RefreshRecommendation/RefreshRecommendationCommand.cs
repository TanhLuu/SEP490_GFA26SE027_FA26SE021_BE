using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RefreshRecommendation;

/// <summary>Recomputes one due list; false when another worker holds its lease.</summary>
public sealed record RefreshRecommendationCommand(RecommendationKey Key) : ICommand<bool>, ISystemRequest;
