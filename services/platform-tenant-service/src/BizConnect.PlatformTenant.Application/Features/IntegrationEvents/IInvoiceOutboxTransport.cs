namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public interface IInvoiceOutboxTransport
{
    Task<int> DispatchDueAsync(CancellationToken ct);
}
