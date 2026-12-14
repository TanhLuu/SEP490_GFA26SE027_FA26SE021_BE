using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
/// <summary>Values the association asks the platform to change; null leaves a value as it is.</summary>
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record TenantChangeRequestInput(string Reason, string? LegalName = null, string? DisplayName = null, string? ShortName = null, string? ContactEmail = null, string? ContactPhone = null, string? AddressText = null, string? TaxId = null);
