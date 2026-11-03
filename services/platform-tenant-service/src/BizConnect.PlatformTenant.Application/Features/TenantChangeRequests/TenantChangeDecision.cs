using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TenantChangeDecision(long Version, string? Reason = null);
