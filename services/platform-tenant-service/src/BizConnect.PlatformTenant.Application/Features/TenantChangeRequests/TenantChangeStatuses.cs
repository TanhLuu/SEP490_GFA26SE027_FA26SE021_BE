using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
public static class TenantChangeStatuses
{
    public static readonly TenantChangeRequestStatus[] Open = [TenantChangeRequestStatus.AWAITING_TENANT, TenantChangeRequestStatus.SUBMITTED];
}
