using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetMemberTradeOpportunities;

public sealed class GetMemberTradeOpportunitiesQueryHandler(IMemberTradeOpportunityReader reader) : IRequestHandler<GetMemberTradeOpportunitiesQuery, MemberTradeOpportunities>
{
    public Task<MemberTradeOpportunities> Handle(GetMemberTradeOpportunitiesQuery request, CancellationToken ct) => reader.ReadAsync(request, ct);
}
