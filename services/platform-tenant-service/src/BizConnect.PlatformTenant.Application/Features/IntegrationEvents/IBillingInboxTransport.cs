namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public interface IBillingInboxTransport
{
    Task ProcessAsync(string payload, CancellationToken ct);
    Task RecordRetryAsync(string payload, CancellationToken ct);
}
