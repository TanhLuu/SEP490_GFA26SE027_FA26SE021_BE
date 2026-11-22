using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;
public sealed class TransitionMembershipCommandHandler(MembershipLifecycleActions actions, MembershipPackageActions packages, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<TransitionMembershipCommand, MembershipView>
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
        var version = target == MembershipStatus.CANCELLED && input.CancelPendingPurchase
            ? await CancelPendingPurchasesAsync(tenant, id, input.Version, ct)
            : input.Version;
        return await store.SerializedAsync(tenant, async () =>
        {
            var member = await actions.LockedAsync(tenant, id, new VersionCommand { Version = version }, ct);
            Rules.Require(MembershipStatusRules.Transition(member.Status, target), 409, "INVALID_MEMBERSHIP_TRANSITION");
            await actions.NoPendingPaymentAsync(id, ct);
            return await actions.ApplyAsync(member, target, target == MembershipStatus.SUSPENDED ? "SUSPENDED" : "TERMINATED", input.Reason.Trim(), ct);
        }, ct);
    }

    /// <summary>
    /// Voids every unpaid purchase of the member the administrator is terminating, through the same path as
    /// "cancel pending purchase" (Billing refuses once money arrived), and returns the version to terminate.
    /// </summary>
    private async Task<long?> CancelPendingPurchasesAsync(Guid tenant, Guid id, long? confirmed, CancellationToken ct)
    {
        Rules.Version((await actions.FindAsync(tenant, id, ct)).Version, confirmed);
        var pending = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PENDING, ct);
        foreach (var term in pending)
            await packages.CancelCoreAsync(await actions.FindAsync(tenant, id, ct), term.SubscriptionId, PackageVoidReasons.AssociationCancelled, actor.AccountId, true, ct);
        // The cancellation itself advanced the version the administrator confirmed.
        return pending.Count == 0 ? confirmed : (await actions.FindAsync(tenant, id, ct)).Version;
    }
}
