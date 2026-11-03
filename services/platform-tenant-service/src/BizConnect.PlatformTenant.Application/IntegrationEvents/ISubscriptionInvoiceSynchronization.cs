namespace BizConnect.PlatformTenant.Application.IntegrationEvents;
public interface ISubscriptionInvoiceSynchronization
{
    Task SynchronizeAsync(Guid tenantId, Guid subscriptionId, Guid? expectedInvoiceId, CancellationToken ct);
}
