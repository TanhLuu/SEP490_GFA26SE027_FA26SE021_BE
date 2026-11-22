using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendations;

// Stored partner recommendations. Reads never call the AI Service; they show the latest stored list
// filtered by the current eligibility of each recommended company.
public sealed record GetNeedRecommendationsQuery(Guid CompanyId, Guid BusinessNeedId, Guid TenantId, int? TopK = null)
    : IQuery<StoredRecommendationsView>;
