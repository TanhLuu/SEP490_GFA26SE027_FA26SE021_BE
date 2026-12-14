using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TenantChangeRequestUpdate(long Version, string Reason, string? LegalName = null, string? DisplayName = null, string? ShortName = null, string? ContactEmail = null, string? ContactPhone = null, string? AddressText = null, string? TaxId = null) : TenantChangeRequestInput(Reason, LegalName, DisplayName, ShortName, ContactEmail, ContactPhone, AddressText, TaxId);
