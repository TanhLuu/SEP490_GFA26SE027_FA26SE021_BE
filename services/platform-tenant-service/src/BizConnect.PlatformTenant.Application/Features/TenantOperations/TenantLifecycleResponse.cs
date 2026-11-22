using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
public sealed record TenantLifecycleResponse(Guid TenantId, TenantStatus Status, DateTimeOffset? ActivatedAt, DateTimeOffset? ClosedAt, DateTimeOffset UpdatedAt, long Version, bool WasAlreadyApplied);
