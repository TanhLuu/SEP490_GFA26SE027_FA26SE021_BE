using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;
public sealed class GetCompanyMembershipQueryHandler(MembershipDisplayReaderActions display, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<GetCompanyMembershipQuery, MembershipSummary>
{
    public async Task<MembershipSummary> Handle(GetCompanyMembershipQuery request, CancellationToken cancellationToken)
    {
        var company = request.CompanyId;
        var id = request.MembershipId;
        var ct = cancellationToken;
        await actor.OwnerAsync(company, ct);
        return await display.MemberAsync(await store.FindAsync<Membership>(x => x.CompanyId == company && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND"), ct);
    }
}
