using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;
public sealed class SetPackageActiveCommandHandler(MembershipCatalogActions actions, ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing) : IRequestHandler<SetPackageActiveCommand, MembershipPackageView>
{
    public async Task<MembershipPackageView> Handle(SetPackageActiveCommand request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return MembershipPackageView.From(r);
    }

    private Task<MembershipPackage> HandleCoreAsync(SetPackageActiveCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.PackageId;
        var active = request.Active;
        var ct = cancellationToken;
        return store.SerializedAsync(tenantId, async () =>
        {
            var package = await actions.PackageAsync(tenantId, id, ct);
            Rules.Require(!active || await billing.CanReceiveAsync(tenantId, ct), 409, "PAYOUT_ACCOUNT_REQUIRED");
            package.Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE;
            package.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(ct);
            return package;
        }, ct);
    }
}
