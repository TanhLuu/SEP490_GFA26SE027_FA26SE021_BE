namespace BizConnect.IAM.Application.Features.CompanyOwners;

public sealed record CompanyOwnerLookupInput(Guid TenantId, IReadOnlyList<Guid> CompanyIds, string? EmailSearch = null);
public sealed record CompanyOwnerRecipient(Guid CompanyId, Guid AccountId, string Email, string DisplayName, string? Phone = null);
/// <summary>An owner account of one company whatever its status, for platform administrators.</summary>
public sealed record CompanyOwnerAccount(Guid AccountId, string Email, string DisplayName, string? Phone, string Status, string? StatusReason);
public interface ICompanyOwnerLookup
{
    /// <summary>Owners who can currently receive messages: active, verified accounts only.</summary>
    Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(CompanyOwnerLookupInput input, CancellationToken ct);
    /// <summary>Every account holding the company's owner role, including suspended ones.</summary>
    Task<IReadOnlyList<CompanyOwnerAccount>> LookupCompanyAsync(Guid companyId, CancellationToken ct);
}

/// <summary>Verified sign-in e-mail of an account that applied to register a company; null when it cannot receive mail.</summary>
public sealed record CompanyApplicantContact(string? Email, string? DisplayName);
public interface ICompanyApplicantLookup
{
    /// <summary>Only an active account with a verified e-mail; it needs no role yet.</summary>
    Task<CompanyApplicantContact?> FindAsync(Guid accountId, CancellationToken ct);
}

public sealed record CompanyRepresentativeName(string? DisplayName);
