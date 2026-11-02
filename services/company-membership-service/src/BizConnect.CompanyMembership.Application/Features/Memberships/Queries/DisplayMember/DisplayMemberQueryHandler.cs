using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMember;
public sealed class DisplayMemberQueryHandler(ICompanyDataStore store, MediatR.ISender mediator, TimeProvider? clock = null) : MembershipDisplayReaderContext(store, mediator, clock), IRequestHandler<DisplayMemberQuery, MembershipSummary>
{
    public async Task<MembershipSummary> Handle(DisplayMemberQuery request, CancellationToken ct)
    {
        var member = request.member;
        return (await mediator.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMembers.DisplayMembersQuery(new([member], 1, 1, 1)), ct)).Items[0];
    }
}
