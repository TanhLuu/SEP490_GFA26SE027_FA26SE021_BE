using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Common;
// An adapter must VERIFY the trusted service and any tenant restriction before constructing this value.
// This is an internal port, not a new token format or a caller-controlled HTTP DTO.
public sealed record BillingServiceIdentity(string ServiceName, Guid? TenantId, string[]? Permissions = null);
public interface IBillingServiceIdentityVerifier
{
    Task<BillingServiceIdentity?> VerifyAsync(string bearer, CancellationToken ct);
}

public interface IBillingServiceActor
{
    void PlatformCaller(Guid tenant, string permission);
    void EventFeeCaller(Guid tenant, string permission);
    void MembershipCaller(Guid tenant, string permission = "billing.membership-fee.create");
}

public sealed class BillingServiceActor : IBillingServiceActor
{
    public BillingServiceIdentity? Identity { get; private set; }

    public void SetVerifiedIdentity(BillingServiceIdentity identity) => Identity = identity;
    public void PlatformCaller(Guid tenant, string permission)
    {
        BillingActor.Require(tenant != Guid.Empty, 400, "INVALID_TENANT_ID");
        BillingActor.Require(Identity is not null, 401, "UNAUTHENTICATED_SERVICE");
        BillingActor.Require(Identity!.ServiceName == "platform-tenant-service" && Identity.TenantId == tenant && Identity.Permissions?.Contains(permission, StringComparer.Ordinal) == true, 403, "PLATFORM_SUBSCRIPTION_CALLER_FORBIDDEN");
    }

    /// <summary>Community & Event (event fees): its service token must be bound to the same tenant.</summary>
    public void EventFeeCaller(Guid tenant, string permission)
    {
        BillingActor.Require(tenant != Guid.Empty, 400, "INVALID_TENANT_ID");
        BillingActor.Require(Identity is not null, 401, "UNAUTHENTICATED_SERVICE");
        BillingActor.Require(Identity!.ServiceName == "community-event-service" && Identity.TenantId == tenant && Identity.Permissions?.Contains(permission, StringComparer.Ordinal) == true, 403, "EVENT_FEE_CALLER_FORBIDDEN");
    }

    public void MembershipCaller(Guid tenant, string permission = "billing.membership-fee.create")
    {
        BillingActor.Require(tenant != Guid.Empty, 400, "INVALID_TENANT_ID");
        BillingActor.Require(Identity is not null, 401, "UNAUTHENTICATED_SERVICE");
        BillingActor.Require(Identity!.ServiceName == "company-membership-service" && Identity.Permissions?.Contains(permission, StringComparer.Ordinal) == true && (Identity.TenantId is null || Identity.TenantId == tenant), 403, "MEMBERSHIP_INVOICE_CALLER_FORBIDDEN");
    }
}
