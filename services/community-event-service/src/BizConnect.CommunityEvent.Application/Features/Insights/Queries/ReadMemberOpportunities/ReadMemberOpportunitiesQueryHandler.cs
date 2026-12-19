using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadMemberOpportunities;
public sealed class ReadMemberOpportunitiesQueryHandler(IMemberOpportunityStore store) : IRequestHandler<ReadMemberOpportunitiesQuery, MemberOpenOpportunities>
{
    public Task<MemberOpenOpportunities> Handle(ReadMemberOpportunitiesQuery request, CancellationToken ct) => store.ReadAsync(request, ct);
}
