using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Common;
public sealed class BillingException(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

public sealed record BillingIdentity(Guid AccountId, string RoleCode, string RoleKind, string ScopeType, Guid? ScopeId);
public interface IBillingIdentityVerifier
{
    Task<BillingIdentity?> VerifyAsync(string bearer, CancellationToken ct);
}

public interface IBillingActor
{
    BillingIdentity? Identity { get; }

    void Association(Guid tenantId);
    void ChannelReader();
}

public sealed class BillingActor : IBillingActor
{
    public BillingIdentity? Identity { get; private set; }

    public void SetVerifiedIdentity(BillingIdentity identity) => Identity = identity;
    public void Association(Guid tenantId)
    {
        Require(tenantId != Guid.Empty, 400, "INVALID_TENANT_ID");
        Require(Identity is not null, 401, "UNAUTHENTICATED");
        Require(Identity!.RoleKind == "SYSTEM" && Identity.RoleCode == "ASSOCIATION_ADMIN" && Identity.ScopeType == "TENANT" && Identity.ScopeId == tenantId, 403, "TENANT_ADMINISTRATION_FORBIDDEN");
    // CUSTOM delegation is denied until its actual IAM financial permission contract is verified.
    }

    public void ChannelReader()
    {
        Require(Identity is not null, 401, "UNAUTHENTICATED");
        Require(Identity!.RoleKind == "SYSTEM" && (Identity.RoleCode == "SUPER_ADMIN" && Identity.ScopeType == "PLATFORM" || Identity.RoleCode == "ASSOCIATION_ADMIN" && Identity.ScopeType == "TENANT" && Identity.ScopeId is not null), 403, "CHANNEL_ACCESS_FORBIDDEN");
    }

    public static void Require(bool condition, int status, string code)
    {
        if (!condition)
            throw new BillingException(status, code);
    }
}

public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int Total);
// <summary>Intentionally empty, not dead code: binding the optional body of activate/deactivate/default to it with strict
/// JSON rejects any caller-supplied field (mass assignment) instead of silently ignoring it.</summary>
public sealed class ConfigurationCommand
{
}
