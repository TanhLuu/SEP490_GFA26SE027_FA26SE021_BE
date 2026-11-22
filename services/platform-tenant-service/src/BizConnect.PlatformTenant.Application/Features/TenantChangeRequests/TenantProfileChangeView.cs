using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
public sealed record TenantProfileChangeView(Guid ChangeId, string Field, string? OldValue, string? NewValue, TenantProfileChangeSource Source, Guid? RequestId, DateTimeOffset ChangedAt);
