using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Domain.Enums;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SetConfigurationActive;

public sealed class SetConfigurationActiveCommandHandler(IEmailConfigurationStore store, TimeProvider clock)
    : IRequestHandler<SetConfigurationActiveCommand, EmailConfigurationView>
{
    public Task<EmailConfigurationView> Handle(SetConfigurationActiveCommand command, CancellationToken cancellationToken) =>
        store.InLockAsync(async ct =>
        {
            var entity = await store.CurrentAsync(ct) ?? throw new AdminFault(404, "EMAIL_CONFIGURATION_NOT_FOUND");
            if (command.Request.Version != entity.Version) throw new AdminFault(409, "CONCURRENCY_CONFLICT");
            entity.Status = command.Active ? CatalogStatus.ACTIVE : CatalogStatus.INACTIVE;
            entity.IsDefault = command.Active; entity.UpdatedByAccountId = command.ActorId; entity.UpdatedAt = clock.GetUtcNow();
            // Activation enables only the global SMTP transport; connection testing remains explicit.
            if (command.Active) EmailConfigurationRules.Configuration(entity);
            await store.SaveAsync(ct);
            return EmailConfigurationView.From(entity);
        }, cancellationToken);
}
