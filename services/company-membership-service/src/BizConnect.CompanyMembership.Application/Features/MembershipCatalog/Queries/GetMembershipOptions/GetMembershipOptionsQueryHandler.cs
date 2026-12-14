using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
public sealed class GetMembershipOptionsQueryHandler(MembershipCatalogActions actions, ICompanyDataStore store, IBusinessActor actor, ITargetTenantValidation tenantValidation, IPlatformMembershipQuota? platformQuota = null) : IRequestHandler<GetMembershipOptionsQuery, MembershipOptions>
{
    public async Task<MembershipOptions> Handle(GetMembershipOptionsQuery request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var tenantId = request.TenantId;
        var ct = cancellationToken;
        var options = await store.TransactionAsync(async () =>
        {
            await actor.OwnerAsync(companyId, ct);
            var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            await ApprovedBusinessProfile.RequireAsync(store, companyId, ct);
            var state = await MembershipRules.TenantAsync(tenantValidation, tenantId, ct);
            var packages = (await store.ListAsync<MembershipPackage>(x => x.TenantId == tenantId && x.Status == ActiveStatus.ACTIVE && x.CurrentVersionId != null, ct)).OrderBy(x => x.Code).ToArray();
            var member = await store.FindAsync<Membership>(x => x.TenantId == tenantId && x.CompanyId == companyId, ct);
            await actions.HydrateAsync(packages, ct, member?.MembershipId);
            // Missing authoritative Billing data is not a zero fee or a FREE package.
            return (Packages: packages, TenantValidationStatus: state.ToString());
        }, ct);
        // Read Platform after the local transaction, using the same ceiling as the package catalog.
        var ceiling = await MembershipPackageView.QuestionCeilingAsync(platformQuota, tenantId, ct);
        return new MembershipOptions(options.Packages.Select(x => MembershipPackageView.From(x, ceiling)).ToArray(),
            "PACKAGE_VERSION_PRICE", options.TenantValidationStatus);
    }
}
