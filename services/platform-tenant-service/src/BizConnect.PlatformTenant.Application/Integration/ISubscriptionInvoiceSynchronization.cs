namespace BizConnect.PlatformTenant.Application.Integration;

public interface ISubscriptionInvoiceSynchronization
{
    Task SynchronizeAsync(Guid tenantId, Guid subscriptionId, Guid? expectedInvoiceId, CancellationToken ct);
}
