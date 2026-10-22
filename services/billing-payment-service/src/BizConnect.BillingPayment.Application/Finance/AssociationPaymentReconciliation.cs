using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Finance;

public sealed record AssociationReconciliationFilter(Guid TenantId, InvoiceSourceType? SourceType, DateTimeOffset From,
    DateTimeOffset To, int Page, int PageSize);
public sealed record PayOsAttemptEvidence(DateTimeOffset CreatedAt, PaymentIntentStatus Status, string? ProviderStatus,
    decimal? ProviderAmountPaid, DateTimeOffset? ProviderSyncedAt);
public sealed record AssociationReconciliationRow(Guid InvoiceId, string InvoiceNumber, Guid TenantId, InvoiceSourceType SourceType,
    InvoiceStatus Status, decimal TotalAmount, decimal PaidAmount, decimal AllocatedAmount,
    IReadOnlyList<PayOsAttemptEvidence> PayOsAttempts)
{
    public decimal KnownProviderAmountPaid => PayOsAttempts.Where(x => x.ProviderSyncedAt != null).Sum(x => x.ProviderAmountPaid ?? 0m);
    public bool ProviderSnapshotComplete => PayOsAttempts.Count > 0 && PayOsAttempts.All(x => x.ProviderSyncedAt != null && x.ProviderAmountPaid != null);
    public IReadOnlyList<string> Differences
    {
        get
        {
            var result = new List<string>();
            if (PaidAmount != AllocatedAmount) result.Add("LEDGER_AMOUNT_MISMATCH");
            if (ProviderSnapshotComplete && KnownProviderAmountPaid != AllocatedAmount ||
                !ProviderSnapshotComplete && KnownProviderAmountPaid > AllocatedAmount) result.Add("PROVIDER_AMOUNT_MISMATCH");
            if (Status == InvoiceStatus.PAID && PaidAmount != TotalAmount || Status == InvoiceStatus.ISSUED && PaidAmount >= TotalAmount && TotalAmount > 0)
                result.Add("INVOICE_STATUS_MISMATCH");
            if (Status == InvoiceStatus.VOID && KnownProviderAmountPaid > 0) result.Add("PAYMENT_ON_VOID_INVOICE");
            return result;
        }
    }
    public string Assessment => Differences.Count > 0 ? "DISCREPANCY" : ProviderSnapshotComplete ? "MATCHED" : "NOT_CHECKED";
}
public interface IAssociationReconciliationStore
{
    Task<Page<AssociationReconciliationRow>> ListAsync(AssociationReconciliationFilter filter, CancellationToken ct);
    Task<AssociationReconciliationRow?> FindAsync(Guid tenantId, Guid invoiceId, CancellationToken ct);
    Task<IReadOnlyList<Guid>> AttemptIdsAsync(Guid tenantId, Guid invoiceId, CancellationToken ct);
}
public interface IAssociationPaymentSynchronization { Task SynchronizeAsync(Guid tenantId, Guid intentId, CancellationToken ct); }

public sealed class AssociationPaymentReconciliation(IBillingActor actor, IAssociationReconciliationStore store,
    IAssociationPaymentSynchronization sync, TimeProvider clock)
{
    private Guid RequireAssociation(Guid? requested)
    {
        var identity = actor.Identity;
        BillingActor.Require(identity != null, 401, "UNAUTHENTICATED");
        BillingActor.Require(identity!.RoleKind == "SYSTEM" && identity.RoleCode == "ASSOCIATION_ADMIN" && identity.ScopeType == "TENANT" &&
            identity.ScopeId is { } id && id != Guid.Empty && (requested == null || requested == id), 403, "RECONCILIATION_FORBIDDEN");
        return identity.ScopeId!.Value;
    }
    public Task<Page<AssociationReconciliationRow>> ListAsync(PaymentReportQuery query, CancellationToken ct)
    {
        var tenant = RequireAssociation(query.TenantId);
        var to = query.To?.ToUniversalTime() ?? clock.GetUtcNow(); var from = query.From?.ToUniversalTime() ?? to.AddDays(-30);
        BillingActor.Require(query.Page >= 1 && query.PageSize is >= 1 and <= 100 && (long)(query.Page - 1) * query.PageSize <= int.MaxValue &&
            from < to && to - from <= TimeSpan.FromDays(366) && query.Status == null &&
            (query.SourceType == null || query.SourceType is InvoiceSourceType.MEMBERSHIP_FEE or InvoiceSourceType.EVENT_FEE), 400, "INVALID_PAYMENT_REPORT_FILTER");
        return store.ListAsync(new(tenant, query.SourceType, from, to, query.Page, query.PageSize), ct);
    }
    public async Task<AssociationReconciliationRow> SynchronizeAsync(Guid invoiceId, Guid? tenantId, CancellationToken ct)
    {
        var tenant = RequireAssociation(tenantId);
        _ = await store.FindAsync(tenant, invoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
        var ids = await store.AttemptIdsAsync(tenant, invoiceId, ct);
        BillingActor.Require(ids.Count > 0, 409, "NO_PAYMENT_ATTEMPT_TO_SYNCHRONIZE");
        BillingActor.Require(ids.Count <= 100, 409, "PAYMENT_SYNCHRONIZATION_REQUIRES_REVIEW");
        foreach (var id in ids) await sync.SynchronizeAsync(tenant, id, ct);
        return await store.FindAsync(tenant, invoiceId, ct) ?? throw new BillingException(404, "INVOICE_NOT_FOUND");
    }
}
