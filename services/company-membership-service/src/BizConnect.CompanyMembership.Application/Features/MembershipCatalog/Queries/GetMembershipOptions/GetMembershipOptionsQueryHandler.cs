using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
public sealed class GetMembershipOptionsQueryHandler(MembershipCatalogActions actions, ICompanyDataStore store, IBusinessActor actor, ITargetTenantValidation tenantValidation) : IRequestHandler<GetMembershipOptionsQuery, MembershipOptions>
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
            await actions.HydrateAsync(packages, ct);
            // Missing authoritative Billing data is not a zero fee or a FREE package.
            return new MembershipOptions(packages, "PACKAGE_VERSION_PRICE", state.ToString());
        }, ct);
    }
}
