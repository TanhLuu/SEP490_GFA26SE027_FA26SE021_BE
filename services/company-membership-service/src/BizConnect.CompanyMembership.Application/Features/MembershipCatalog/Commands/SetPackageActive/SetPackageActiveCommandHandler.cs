using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;
public sealed class SetPackageActiveCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null) : MembershipCatalogContext(store, actor, clock, tenantValidation, promotions, memberships, mediator, platformQuota), IRequestHandler<SetPackageActiveCommand, MembershipPackage>
{
    public Task<MembershipPackage> Handle(SetPackageActiveCommand request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.PackageId;
        var active = request.Active;
        var ct = cancellationToken;
        return store.SerializedAsync(tenantId, async () =>
        {
            var package = await PackageAsync(tenantId, id, ct);
            package.Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE;
            package.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(ct);
            return package;
        }, ct);
    }
}
