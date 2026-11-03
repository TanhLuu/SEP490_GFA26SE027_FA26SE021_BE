namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public interface ISubscriptionInvoiceSynchronization
{
    Task SynchronizeAsync(Guid tenantId, Guid subscriptionId, Guid? expectedInvoiceId, CancellationToken ct);
}
