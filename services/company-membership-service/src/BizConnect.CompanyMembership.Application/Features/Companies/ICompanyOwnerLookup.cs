using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Companies;
public interface ICompanyOwnerLookup
{
    Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenantId, IReadOnlyList<Guid> companyIds, CancellationToken ct);
    Task<IReadOnlyList<Guid>> AssociationAdminsAsync(Guid tenantId, CancellationToken ct) => throw new BusinessException(503, "ASSOCIATION_ADMIN_LOOKUP_UNAVAILABLE");
}
