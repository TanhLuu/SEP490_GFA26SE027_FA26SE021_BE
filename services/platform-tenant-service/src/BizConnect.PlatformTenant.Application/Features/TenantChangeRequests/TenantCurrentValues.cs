namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
/// <summary>The association's current verified values next to a proposal, so a reviewer sees old → new.</summary>
public sealed record TenantCurrentValues(string LegalName, string DisplayName, string? ShortName, string? ContactEmail, string? ContactPhone, string? AddressText, string Status, string? TaxId = null);
