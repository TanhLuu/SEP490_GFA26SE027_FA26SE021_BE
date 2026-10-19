using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed record ApprovedBusinessRegistration(Guid RegistrationId, BusinessRegistrationStatus Status, DateTimeOffset? ReviewedAt,
    IReadOnlyList<RegistrationDocumentView> Documents);

public static class ApprovedBusinessProfile
{
    public static async Task<BusinessRegistration?> FindAsync(ICompanyStore store, Guid companyId, CancellationToken ct) =>
        (await store.ListAsync<BusinessRegistration>(x => x.CompanyId == companyId && x.Status == BusinessRegistrationStatus.APPROVED, ct))
        .OrderByDescending(x => x.ReviewedAt).ThenByDescending(x => x.CreatedAt).FirstOrDefault();

    public static async Task<BusinessRegistration> RequireAsync(ICompanyStore store, Guid companyId, CancellationToken ct) =>
        await FindAsync(store, companyId, ct) ?? throw new BusinessException(409, "BUSINESS_REGISTRATION_NOT_APPROVED");

    public static async Task<ApprovedBusinessRegistration?> ViewAsync(ICompanyStore store, Guid companyId, CancellationToken ct)
    {
        var registration = await FindAsync(store, companyId, ct);
        if (registration is null) return null;
        return new(registration.RegistrationId, registration.Status, registration.ReviewedAt,
            await RegistrationDocumentViews.ReadAsync(store, registration.RegistrationId, ct));
    }
}
