using MediatR;

using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNewRecommendationsCount;

public sealed record GetNewRecommendationsCountQuery(Guid CompanyId, Guid TenantId) : IQuery<NewRecommendationsCountView>;
