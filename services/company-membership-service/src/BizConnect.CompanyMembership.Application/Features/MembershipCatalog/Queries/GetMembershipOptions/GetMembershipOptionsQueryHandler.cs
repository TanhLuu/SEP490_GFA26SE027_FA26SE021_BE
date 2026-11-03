using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
public sealed class GetMembershipOptionsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null) : MembershipCatalogContext(store, actor, clock, tenantValidation, promotions, memberships, mediator, platformQuota), IRequestHandler<GetMembershipOptionsQuery, MembershipOptions>
{
    public Task<MembershipOptions> Handle(GetMembershipOptionsQuery request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var tenantId = request.TenantId;
        var ct = cancellationToken;
        return store.TransactionAsync(async () =>
        {
            await actor.OwnerAsync(companyId, ct);
            var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            await ApprovedBusinessProfile.RequireAsync(store, companyId, ct);
            var state = await MembershipRules.TenantAsync(tenantValidation, tenantId, ct);
            var packages = (await store.ListAsync<MembershipPackage>(x => x.TenantId == tenantId && x.Status == ActiveStatus.ACTIVE && x.CurrentVersionId != null, ct)).OrderBy(x => x.Code).ToArray();
            await HydrateAsync(packages, ct);
            // Missing authoritative Billing data is not a zero fee or a FREE package.
            return new MembershipOptions(packages, "PACKAGE_VERSION_PRICE", state.ToString());
        }, ct);
    }
}
