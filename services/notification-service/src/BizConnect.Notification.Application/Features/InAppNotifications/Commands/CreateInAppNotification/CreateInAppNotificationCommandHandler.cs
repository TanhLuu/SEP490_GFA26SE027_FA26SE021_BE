using MediatR;

namespace BizConnect.Notification.Application.Features.InAppNotifications.Commands.CreateInAppNotification;

public sealed class CreateInAppNotificationCommandHandler(IInAppNotificationStore store, IInAppNotificationPublisher publisher, TimeProvider clock)
    : IRequestHandler<CreateInAppNotificationCommand, InAppNotificationResult>
{
    public async Task<InAppNotificationResult> Handle(CreateInAppNotificationCommand command, CancellationToken ct)
    {
        InAppNotificationRules.Validate(command.Producer, command.Request);
        var (result, created) = await store.CreateAsync(command.Producer, command.Request, clock.GetUtcNow(), ct);
        if (created.Count > 0)
        {
            try { await publisher.PublishAsync(created, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { /* Clients re-read the inbox on reconnect; delivery is durable in the database. */ }
        }
        return result;
    }
}
