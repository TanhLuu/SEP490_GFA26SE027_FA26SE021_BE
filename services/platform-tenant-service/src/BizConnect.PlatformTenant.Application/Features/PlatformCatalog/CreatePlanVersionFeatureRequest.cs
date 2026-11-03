using System.Text.Json.Serialization;

namespace BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CreatePlanVersionFeatureRequest(Guid FeatureId);
