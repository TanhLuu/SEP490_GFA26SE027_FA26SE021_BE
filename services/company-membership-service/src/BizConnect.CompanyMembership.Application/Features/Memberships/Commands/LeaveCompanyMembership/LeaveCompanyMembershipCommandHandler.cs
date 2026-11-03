using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Commands.LeaveCompanyMembership;
public sealed class LeaveCompanyMembershipCommandHandler(ICompanyDataStore store, MediatR.ISender lifecycle, MediatR.ISender packages, MediatR.ISender mediator) : MembershipLeaveContext(store, lifecycle, packages, mediator), IRequestHandler<LeaveCompanyMembershipCommand, Membership>
{
    public async Task<Membership> Handle(LeaveCompanyMembershipCommand request, CancellationToken ct)
    {
        var company = request.company;
        var id = request.id;
        var input = request.input;
        var member = await lifecycle.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership.GetCompanyMembershipQuery(company, id), ct);
        Rules.Version(member.Version, input.Version);
        var version = member.Version;
        if (input.CancelPendingPurchase)
        {
            var pending = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == id && x.Status == PackageSubscriptionStatus.PENDING, ct);
            foreach (var term in pending)
                await packages.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageCancel.PackageCancelCommand(company, id, term.SubscriptionId), ct);
            // The cancellation itself advanced the version the owner confirmed.
            if (pending.Count > 0)
                version = (await lifecycle.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership.GetCompanyMembershipQuery(company, id), ct)).Version;
        }

        return await lifecycle.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Commands.MembershipLeave.MembershipLeaveCommand(company, id, new VersionCommand { Version = version }), ct);
    }
}
