namespace BizConnect.PlatformTenant.Application.Integration;

public interface ISubscriptionInvoiceCancellation
{
    Task CancelAsync(PlatformSubscriptionInvoiceRequested source, string reason, CancellationToken ct);
}
