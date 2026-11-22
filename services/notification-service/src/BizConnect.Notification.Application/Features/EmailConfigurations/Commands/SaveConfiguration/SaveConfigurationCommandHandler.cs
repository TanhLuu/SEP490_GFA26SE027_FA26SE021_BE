using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SaveConfiguration;

public sealed class SaveConfigurationCommandHandler(IEmailConfigurationStore store, ICredentialCipher cipher, TimeProvider clock)
    : IRequestHandler<SaveConfigurationCommand, EmailConfigurationView>
{
    public Task<EmailConfigurationView> Handle(SaveConfigurationCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        EmailConfigurationRules.RawConfiguration(request);
        return store.InLockAsync(async ct =>
        {
            var current = await store.CurrentAsync(ct);
            if (current is null && request.Version is not null || current is not null && current.Version != request.Version)
                throw new AdminFault(409, "CONCURRENCY_CONFLICT");
            // The platform SMTP sender is the only e-mail provider; the id stays in the API for compatibility.
            if ((request.NotificationProviderId ?? GlobalSmtp.ProviderId) != GlobalSmtp.ProviderId)
                throw new AdminFault(400, "EMAIL_PROVIDER_INVALID");
            EmailConfigurationRules.Replacement(request.Credential);
            var now = clock.GetUtcNow();
            var entity = current ?? new EmailConfiguration { EmailConfigurationId = Guid.NewGuid(), CreatedByAccountId = command.ActorId,
                CreatedAt = now, Status = CatalogStatus.INACTIVE, IsDefault = true };
            entity.SmtpHost = request.SmtpHost?.Trim() ?? ""; entity.SmtpPort = request.SmtpPort;
            entity.SecurityMode = request.SecurityMode; entity.AuthType = request.AuthType;
            entity.Username = request.Username?.Trim(); entity.FromEmail = request.FromEmail?.Trim() ?? "";
            entity.FromDisplayName = request.FromDisplayName?.Trim() ?? ""; entity.ReplyToEmail = request.ReplyToEmail?.Trim();
            entity.UpdatedAt = now; entity.UpdatedByAccountId = current is null ? null : command.ActorId;
            if (entity.AuthType == EmailAuthType.NONE)
            {
                entity.Username = null; entity.CredentialCiphertext = null; entity.CredentialKeyVersion = null;
            }
            else if (!string.IsNullOrEmpty(request.Credential))
            {
                var protectedValue = cipher.Protect(request.Credential, entity.EmailConfigurationId);
                entity.CredentialCiphertext = protectedValue.Ciphertext; entity.CredentialKeyVersion = protectedValue.KeyVersion;
            }
            EmailConfigurationRules.Configuration(entity);
            if (current is null) store.Add(entity);
            await store.SaveAsync(ct);
            return EmailConfigurationView.From(entity);
        }, cancellationToken);
    }
}
