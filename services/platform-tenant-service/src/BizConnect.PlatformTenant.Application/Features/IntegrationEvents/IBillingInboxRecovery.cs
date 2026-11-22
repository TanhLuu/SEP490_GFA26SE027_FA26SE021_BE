namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public interface IBillingInboxRecovery
{
    Task RecoverAsync(CancellationToken ct);
}
