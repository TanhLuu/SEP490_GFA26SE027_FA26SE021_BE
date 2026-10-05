namespace BizConnect.PlatformTenant.Application.Abstractions;

public sealed record OutboxDispatchResult(int Attempted, int Published, int Failed);

public interface IOutboxDispatcher
{
    Task<OutboxDispatchResult> DispatchDueAsync(CancellationToken cancellationToken);
}
