namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public interface ISubscriptionInvoiceCancellation
{
    Task CancelAsync(PlatformSubscriptionInvoiceRequested source, string reason, CancellationToken ct);
}
