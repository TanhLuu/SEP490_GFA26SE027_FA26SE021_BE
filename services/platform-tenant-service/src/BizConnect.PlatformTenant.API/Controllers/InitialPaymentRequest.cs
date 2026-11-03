

namespace BizConnect.PlatformTenant.API.Controllers;
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record InitialPaymentRequest(Guid ClientRequestId, string? ReturnOrigin = null, string? ReturnPath = null);
