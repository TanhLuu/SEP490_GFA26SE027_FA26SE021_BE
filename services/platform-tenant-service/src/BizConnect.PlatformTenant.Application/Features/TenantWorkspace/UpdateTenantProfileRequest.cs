using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
/// <summary>The description is the only value an association changes freely; identity and contacts need a change request.
/// Unknown members are refused so an old client sending identity values gets an error instead of a silent no-op.</summary>
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UpdateTenantProfileRequest(string? Description, DateTimeOffset? ExpectedUpdatedAt = null);
