using BizConnect.BillingPayment.Application.Common;

namespace BizConnect.BillingPayment.Application.Features.TenantLifecycle;
public static class TenantLifecycleRules
{
    public static BillingIdentity RequirePlatform(IBillingActor actor, Guid tenant)
    {
        BillingActor.Require(actor.Identity is not null, 401, "UNAUTHENTICATED");
        BillingActor.Require(actor.Identity is { RoleKind: "SYSTEM", RoleCode: "SUPER_ADMIN", ScopeType: "PLATFORM" }, 403, "PLATFORM_FINANCE_FORBIDDEN");
        BillingActor.Require(tenant != Guid.Empty, 400, "INVALID_TENANT_ID");
        return actor.Identity!;
    }
}
