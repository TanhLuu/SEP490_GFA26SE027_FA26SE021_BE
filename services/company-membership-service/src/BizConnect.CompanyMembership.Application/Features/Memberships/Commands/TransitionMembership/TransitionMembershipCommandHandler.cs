using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
public sealed class TransitionMembershipCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, MediatR.ISender deferred, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipLifecycleContext(store, actor, clock, quota, deferred, queries, memberships, mediator), IRequestHandler<TransitionMembershipCommand, Membership>
{
    public async Task<Membership> Handle(TransitionMembershipCommand request, CancellationToken cancellationToken)
    {
        var tenant = request.TenantId;
        var id = request.MembershipId;
        var target = request.Target;
        var input = request.Input;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenant, ct);
        MembershipManagementRules.Reason(input.Reason);
        return await store.SerializedAsync(tenant, async () =>
        {
            var member = await LockedAsync(tenant, id, input, ct);
            Rules.Require(MembershipManagementRules.Transition(member.Status, target), 409, "INVALID_MEMBERSHIP_TRANSITION");
            await NoPendingPaymentAsync(id, ct);
            return await ApplyAsync(member, target, target == MembershipStatus.SUSPENDED ? "SUSPENDED" : "TERMINATED", input.Reason.Trim(), ct);
        }, ct);
    }
}
