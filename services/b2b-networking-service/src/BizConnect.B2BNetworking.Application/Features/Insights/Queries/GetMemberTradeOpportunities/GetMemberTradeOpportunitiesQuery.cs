using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetMemberTradeOpportunities;

/// <summary>Service-to-service read for Insights; no signed-in actor.</summary>
public sealed record GetMemberTradeOpportunitiesQuery(Guid Tenant, Guid Company) : IQuery<MemberTradeOpportunities>, ISystemRequest
{
    public const int Take = 3;
}
