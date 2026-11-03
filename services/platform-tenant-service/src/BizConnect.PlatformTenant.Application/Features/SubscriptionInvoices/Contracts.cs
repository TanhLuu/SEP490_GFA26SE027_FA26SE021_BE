using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Features.SubscriptionInvoices;
/// <summary>The Billing invoice raised for one Platform subscription term.</summary>
public sealed record SubscriptionInvoice(Guid InvoiceId, string? SourceType, Guid SourceId, Guid TenantId, string? PayerType, Guid PayerId, string? PayeeType, bool HasPayee, string? Status, decimal PaidAmount, decimal TotalAmount);
public interface ISubscriptionInvoiceSource
{
    Task<SubscriptionInvoice> GetAsync(Guid tenantId, Guid subscriptionId, CancellationToken ct);
}

public interface ISubscriptionInvoiceCancellationStore
{
    /// <summary>Locks the tenant row, loads it with its terms and their plan versions (null when missing), runs
    /// <paramref name = "work"/> and saves everything in one transaction.</summary>
    Task InTenantLockAsync(Guid tenantId, Func<Tenant?, CancellationToken, Task> work, CancellationToken ct);
    /// <summary>The registration that created the tenant, tracked in the same transaction.</summary>
    Task<AssociationRegistration?> RegistrationAsync(Guid tenantId, CancellationToken ct);
}
