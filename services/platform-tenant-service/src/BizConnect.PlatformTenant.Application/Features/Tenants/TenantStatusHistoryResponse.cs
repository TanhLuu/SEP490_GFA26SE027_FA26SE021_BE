using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.Tenants;
public sealed record TenantStatusHistoryResponse(Guid HistoryId, TenantStatus? FromStatus, TenantStatus ToStatus, Guid? ChangedByAccountId, DateTimeOffset ChangedAt, string? Reason = null);
