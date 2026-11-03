using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementMembers;
public sealed class ReadEngagementMembersQueryHandler(IEngagementMemberReader reader) : IRequestHandler<ReadEngagementMembersQuery, EngagementMemberPage>
{
    public Task<EngagementMemberPage> Handle(ReadEngagementMembersQuery r, CancellationToken ct) => reader.ActiveAsync(r.Tenant, r.After, r.Size, ct);
}
