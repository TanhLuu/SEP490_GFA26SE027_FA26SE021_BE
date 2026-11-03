namespace BizConnect.PlatformTenant.Application.IntegrationEvents;
public interface IBillingInboxTransport
{
    Task ProcessAsync(string payload, CancellationToken ct);
    Task RecordRetryAsync(string payload, CancellationToken ct);
}

public interface IBillingInboxRecovery
{
    Task RecoverAsync(CancellationToken ct);
}
