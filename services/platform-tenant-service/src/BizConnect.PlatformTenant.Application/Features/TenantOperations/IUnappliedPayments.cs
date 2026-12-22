namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
/// <summary>Package payments Billing confirmed but Platform could not apply, for example because the association had closed.</summary>
public interface IUnappliedPayments
{
    Task<IReadOnlyList<UnappliedPayment>> ListAsync(Guid tenantId, CancellationToken ct);
    /// <summary>Applies the payment to its term; throws a conflict and keeps it in the list when it still cannot be applied.</summary>
    Task ApplyAsync(Guid tenantId, Guid eventId, CancellationToken ct);
    /// <summary>Records that the platform settled the money outside the system; it leaves the list.</summary>
    Task SettleAsync(Guid tenantId, Guid eventId, Guid actorId, string note, DateTimeOffset now, CancellationToken ct);
}

public sealed record UnappliedPayment(Guid EventId, Guid InvoiceId, Guid SubscriptionId, DateTimeOffset PaidAt, DateTimeOffset ReceivedAt);
