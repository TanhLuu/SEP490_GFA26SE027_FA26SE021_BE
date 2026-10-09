namespace BizConnect.CompanyMembership.Application.Business;
public sealed record CompanyOwnerRecipient(Guid CompanyId, Guid AccountId, string Email, string DisplayName);
public interface ICompanyOwnerLookup
{ Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenantId, IReadOnlyList<Guid> companyIds, CancellationToken ct); }
