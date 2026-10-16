namespace BizConnect.CompanyMembership.Application.Business;
public sealed record CompanyOwnerRecipient(Guid CompanyId, Guid AccountId, string Email, string DisplayName, string? Phone = null);
public interface ICompanyOwnerLookup
{ Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenantId, IReadOnlyList<Guid> companyIds, CancellationToken ct);
  Task<IReadOnlyList<Guid>> AssociationAdminsAsync(Guid tenantId, CancellationToken ct) => throw new BusinessException(503, "ASSOCIATION_ADMIN_LOOKUP_UNAVAILABLE");
}
