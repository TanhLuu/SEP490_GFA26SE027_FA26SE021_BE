using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;
public sealed class SubmitApplicationCommandHandler(MembershipApplicationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation) : IRequestHandler<SubmitApplicationCommand, MembershipApplicationView>
{
    public async Task<MembershipApplicationView> Handle(SubmitApplicationCommand request, CancellationToken cancellationToken)
    {
        var id = request.ApplicationId;
        var input = request.Input;
        var ct = cancellationToken;
        await actor.ApplicantAsync(ct);
        var candidate = (await store.ListAsync<MembershipApplication>(x => x.ApplicationId == id, ct)).SingleOrDefault() ?? throw new BusinessException(404, "APPLICATION_NOT_FOUND");
        await actor.OwnerAsync(candidate.CompanyId, ct);
        return await store.SerializedAsync(candidate.TenantId, async () =>
        {
            var application = await actions.OwnerApplicationAsync(id, ct);
            Rules.Version(application.Version, input.Version);
            Rules.Require(application.Status == MembershipApplicationStatus.DRAFT, 409, "INVALID_APPLICATION_TRANSITION");
            var company = await actions.OwnerCompanyAsync(application.CompanyId, ct);
            Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
            await MembershipRules.TenantAsync(tenantValidation, application.TenantId, ct);
            await ApprovedBusinessProfile.RequireAsync(store, company.CompanyId, ct);
            await actions.EnsureAvailableAsync(company.CompanyId, application.TenantId, application.ApplicationId, ct);
            application.Status = MembershipApplicationStatus.SUBMITTED;
            application.SubmittedAt = clock.GetUtcNow();
            await actions.SaveAsync(application, ct);
            return await actions.ViewAsync(application, ct);
        }, ct);
    }
}
