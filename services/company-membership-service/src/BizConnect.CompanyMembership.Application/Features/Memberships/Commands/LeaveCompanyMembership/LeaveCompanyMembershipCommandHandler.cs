using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership;
public sealed class LeaveCompanyMembershipCommandHandler(MembershipPackageActions membershipPackageActions, MembershipLifecycleActions membershipLifecycleActions, MembershipDisplayReaderActions display, IBusinessActor actor, ICompanyDataStore store) : IRequestHandler<LeaveCompanyMembershipCommand, MembershipView>
{
    public async Task<MembershipView> Handle(LeaveCompanyMembershipCommand request, CancellationToken ct)
    {
        var r = await HandleCoreAsync(request, ct);
        return MembershipView.From(r);
    }

    private async Task<Membership> HandleCoreAsync(LeaveCompanyMembershipCommand request, CancellationToken ct)
    {
        var company = request.company;
        var id = request.id;
        var input = request.input;
        var member = await display.OwnedAsync(actor, company, id, ct);
        Rules.Version(member.Version, input.Version);
        var version = member.Version;
        if (input.CancelPendingPurchase)
        {
            var pending = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PENDING, ct);
            foreach (var term in pending)
                await membershipPackageActions.PackageCancelAsync(company, id, term.SubscriptionId, ct);
            // The cancellation itself advanced the version the owner confirmed.
            if (pending.Count > 0)
                version = (await display.OwnedAsync(actor, company, id, ct)).Version;
        }

        return await membershipLifecycleActions.MembershipLeaveAsync(company, id, new VersionCommand { Version = version }, ct);
    }
}
