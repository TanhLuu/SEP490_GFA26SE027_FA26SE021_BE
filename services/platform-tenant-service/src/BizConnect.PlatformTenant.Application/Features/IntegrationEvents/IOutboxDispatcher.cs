namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
public interface IOutboxDispatcher
{
    Task<OutboxDispatchResult> DispatchDueAsync(CancellationToken cancellationToken);
}
