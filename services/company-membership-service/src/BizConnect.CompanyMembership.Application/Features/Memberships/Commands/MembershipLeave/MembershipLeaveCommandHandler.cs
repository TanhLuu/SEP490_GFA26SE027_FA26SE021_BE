using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipLeave;
public sealed class MembershipLeaveCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, MediatR.ISender deferred, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipLifecycleContext(store, actor, clock, quota, deferred, queries, memberships, mediator), IRequestHandler<MembershipLeaveCommand, Membership>
{
    public async Task<Membership> Handle(MembershipLeaveCommand request, CancellationToken ct)
    {
        var company = request.company;
        var id = request.id;
        var input = request.input;
        var existing = await mediator.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership.GetCompanyMembershipQuery(company, id), ct);
        return await store.SerializedAsync(existing.TenantId, async () =>
        {
            var member = await LockedAsync(existing.TenantId, id, input, ct);
            Rules.Require(member.CompanyId == company, 404, "MEMBERSHIP_NOT_FOUND");
            Rules.Require(member.Status != MembershipStatus.CANCELLED, 409, "INVALID_MEMBERSHIP_TRANSITION");
            await NoPendingPaymentAsync(id, ct);
            return await ApplyAsync(member, MembershipStatus.CANCELLED, "LEFT", null, ct);
        }, ct);
    }
}
