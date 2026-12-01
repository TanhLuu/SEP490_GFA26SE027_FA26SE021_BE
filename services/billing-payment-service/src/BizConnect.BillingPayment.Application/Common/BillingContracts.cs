using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Common;
public sealed class BillingException(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

/// <summary>The caller's live IAM role in the selected scope; <c>Permissions</c> are that role's effective permissions.</summary>
public sealed record BillingIdentity(Guid AccountId, string RoleCode, string RoleKind, string ScopeType, Guid? ScopeId,
    IReadOnlyCollection<string>? Permissions = null)
{
    public bool Has(string permission) => Permissions?.Contains(permission) == true;
}

/// <summary>IAM permissions Billing grants to association staff (CUSTOM roles).</summary>
public static class BillingPermissions
{
    /// <summary>Read-only: the association's membership and event fee invoices.</summary>
    public const string InvoiceRead = "BILLING_INVOICE_READ";
}
public interface IBillingIdentityVerifier
{
    Task<BillingIdentity?> VerifyAsync(string bearer, CancellationToken ct);
}

/// <summary>Verifies IAM's short-lived proof that the caller just re-entered their password (and MFA code) for <c>purpose</c>.</summary>
public interface IStepUpVerifier
{
    Task<bool> VerifyAsync(string? proof, Guid accountId, string purpose, CancellationToken ct);
}

public interface IBillingActor
{
    BillingIdentity? Identity { get; }

    void Association(Guid tenantId);

    /// <summary>
    /// Association Admin, or staff of the association holding <see cref="BillingPermissions.InvoiceRead"/>.
    /// Returns true for staff, who only see what companies pay the association.
    /// </summary>
    bool AssociationInvoices(Guid tenantId, string deniedCode = "INVOICE_READ_FORBIDDEN");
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
    // Payout accounts and invoice actions stay with the Association Admin; staff only read invoices (AssociationInvoices).
    }

    public bool AssociationInvoices(Guid tenantId, string deniedCode = "INVOICE_READ_FORBIDDEN")
    {
        Require(tenantId != Guid.Empty, 400, "INVALID_TENANT_ID");
        Require(Identity is not null, 401, "UNAUTHENTICATED");
        var identity = Identity!;
        var inTenant = identity.ScopeType == "TENANT" && identity.ScopeId == tenantId;
        if (inTenant && identity.RoleKind == "SYSTEM" && identity.RoleCode == "ASSOCIATION_ADMIN")
            return false;
        Require(inTenant && identity.RoleKind == "CUSTOM" && identity.Has(BillingPermissions.InvoiceRead), 403, deniedCode);
        return true;
    }


    public static void Require(bool condition, int status, string code)
    {
        if (!condition)
            throw new BillingException(status, code);
    }
}

public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int Total);
