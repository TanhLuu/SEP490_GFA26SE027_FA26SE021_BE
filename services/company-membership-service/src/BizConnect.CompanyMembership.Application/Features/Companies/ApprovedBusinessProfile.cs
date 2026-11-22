using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Companies;
public static class ApprovedBusinessProfile
{
    public static async Task<BusinessRegistration?> FindAsync(ICompanyDataStore store, Guid companyId, CancellationToken ct) => (await store.ListAsync<BusinessRegistration>(x => x.CompanyId == companyId && x.Status == BusinessRegistrationStatus.APPROVED, ct)).OrderByDescending(x => x.ReviewedAt).ThenByDescending(x => x.CreatedAt).FirstOrDefault();
    public static async Task<BusinessRegistration> RequireAsync(ICompanyDataStore store, Guid companyId, CancellationToken ct) => await FindAsync(store, companyId, ct) ?? throw new BusinessException(409, "BUSINESS_REGISTRATION_NOT_APPROVED");
    public static async Task<ApprovedBusinessRegistration?> ViewAsync(ICompanyDataStore store, Guid companyId, CancellationToken ct)
    {
        var registration = await FindAsync(store, companyId, ct);
        if (registration is null)
            return null;
        return new(registration.RegistrationId, registration.Status, registration.ReviewedAt, await RegistrationDocumentViews.ReadAsync(store, registration.RegistrationId, ct));
    }
}
