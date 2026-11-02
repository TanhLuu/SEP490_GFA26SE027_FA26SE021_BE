namespace BizConnect.PlatformTenant.Application.IntegrationEvents;
public interface ISubscriptionInvoiceCancellation
{
    Task CancelAsync(PlatformSubscriptionInvoiceRequested source, string reason, CancellationToken ct);
}
