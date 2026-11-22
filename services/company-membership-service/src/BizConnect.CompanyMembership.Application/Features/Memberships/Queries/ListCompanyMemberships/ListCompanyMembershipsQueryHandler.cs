using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;
public sealed class ListCompanyMembershipsQueryHandler(MembershipDisplayReaderActions display, IBusinessActor actor, ICompanyQueryStore queries) : IRequestHandler<ListCompanyMembershipsQuery, MembershipPage<MembershipSummary>>
{
    public async Task<MembershipPage<MembershipSummary>> Handle(ListCompanyMembershipsQuery request, CancellationToken cancellationToken)
    {
        var company = request.CompanyId;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.OwnerAsync(company, ct);
        return await display.MembersAsync(await queries.PageAsync<Membership>(x => x.CompanyId == company, x => x.MembershipId, page, size, ct), ct);
    }
}
