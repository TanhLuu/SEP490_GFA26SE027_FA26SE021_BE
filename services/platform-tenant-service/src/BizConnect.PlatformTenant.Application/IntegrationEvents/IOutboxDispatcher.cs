namespace BizConnect.PlatformTenant.Application.IntegrationEvents;
public sealed record OutboxDispatchResult(int Attempted, int Published, int Failed);
public interface IOutboxDispatcher
{
    Task<OutboxDispatchResult> DispatchDueAsync(CancellationToken cancellationToken);
}
