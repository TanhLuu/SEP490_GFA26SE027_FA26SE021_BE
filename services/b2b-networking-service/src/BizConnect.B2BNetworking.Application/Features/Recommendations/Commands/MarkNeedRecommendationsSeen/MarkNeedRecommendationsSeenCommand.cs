using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.MarkNeedRecommendationsSeen;

public sealed record MarkNeedRecommendationsSeenCommand(Guid CompanyId, Guid BusinessNeedId, Guid TenantId,
    IReadOnlyList<Guid> CompanyIds) : ICommand<Unit>;
