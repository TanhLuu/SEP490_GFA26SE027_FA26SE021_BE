using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Matching.Commands.ExplainRecommendation;

public sealed record ExplainRecommendationCommand(Guid TenantId, Guid OwnerCompanyId, Guid SubjectId,
    Guid RecommendedCompanyId, Guid ClientRequestId) : ICommand<RecommendationExplanationView>;
