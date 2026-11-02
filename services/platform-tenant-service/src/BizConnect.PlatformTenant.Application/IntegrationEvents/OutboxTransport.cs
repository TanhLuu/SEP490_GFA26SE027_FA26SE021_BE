namespace BizConnect.PlatformTenant.Application.IntegrationEvents;
public interface IInvoiceOutboxTransport
{
    Task<int> DispatchDueAsync(CancellationToken ct);
}

public interface ISupportNoticeTransport
{
    Task<bool> SendOneAsync(CancellationToken ct);
}
