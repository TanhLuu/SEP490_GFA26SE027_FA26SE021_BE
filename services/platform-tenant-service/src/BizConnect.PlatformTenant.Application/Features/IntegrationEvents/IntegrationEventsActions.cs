namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public sealed class IntegrationEventsActions(IInvoiceOutboxTransport transport)
{
    public Task<int> PublishSubscriptionInvoiceRequestsAsync(CancellationToken ct) => transport.DispatchDueAsync(ct);
}
