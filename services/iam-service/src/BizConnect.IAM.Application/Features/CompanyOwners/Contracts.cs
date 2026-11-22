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

public sealed record CompanyRepresentativeName(string? DisplayName);
