namespace BizConnect.PlatformTenant.Application.Features.Tenants;
/// <summary>Subdomain: the association's portal address on BizConnect, assigned by Super Admin; read-only here.
/// LegalName and TaxId are shown read-only; they change only through an approved change request.</summary>
public sealed record TenantProfileResponse(string DisplayName, string? ShortName, string? Description, string? ContactEmail, string? ContactPhone, string? AddressText, DateTimeOffset UpdatedAt, string? Subdomain, string? LegalName = null, string? TaxId = null);
