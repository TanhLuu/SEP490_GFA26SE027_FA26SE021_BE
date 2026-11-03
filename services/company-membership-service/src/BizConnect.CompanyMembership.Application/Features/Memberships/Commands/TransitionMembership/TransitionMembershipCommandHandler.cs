using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
public sealed class TransitionMembershipCommandHandler(MembershipLifecycleActions actions, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<TransitionMembershipCommand, MembershipView>
{
    public async Task<MembershipView> Handle(TransitionMembershipCommand request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return MembershipView.From(r);
    }

    private async Task<Membership> HandleCoreAsync(TransitionMembershipCommand request, CancellationToken cancellationToken)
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
            var member = await actions.LockedAsync(tenant, id, input, ct);
            Rules.Require(MembershipStatusRules.Transition(member.Status, target), 409, "INVALID_MEMBERSHIP_TRANSITION");
            await actions.NoPendingPaymentAsync(id, ct);
            return await actions.ApplyAsync(member, target, target == MembershipStatus.SUSPENDED ? "SUSPENDED" : "TERMINATED", input.Reason.Trim(), ct);
        }, ct);
    }
}
