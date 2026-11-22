using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Commands.CreateTemplateVersion;

public sealed class CreateTemplateVersionCommandHandler(IEmailTemplateStore store, TimeProvider clock)
    : IRequestHandler<CreateTemplateVersionCommand, TemplateVersionView>
{
    public Task<TemplateVersionView> Handle(CreateTemplateVersionCommand command, CancellationToken cancellationToken) =>
        store.InLockAsync(async ct =>
        {
            var template = await store.FindAsync(command.TemplateId, ct) ?? throw new AdminFault(404, "EMAIL_TEMPLATE_NOT_FOUND");
            TemplatePolicy.Validate(template.Code, command.Request);
            var maximum = (await store.VersionsAsync(command.TemplateId, ct)).Select(v => (int?)v.VersionNo).Max() ?? 0;
            if (maximum == int.MaxValue) throw new AdminFault(409, "CONCURRENCY_CONFLICT");
            var entity = new NotificationTemplateVersion { TemplateVersionId = Guid.NewGuid(), NotificationTemplateId = command.TemplateId,
                VersionNo = maximum + 1, Channel = NotificationChannel.EMAIL, SubjectTemplate = command.Request.SubjectTemplate,
                BodyTemplate = command.Request.BodyTemplate, CreatedAt = clock.GetUtcNow() };
            store.AddVersion(entity);
            await store.SaveAsync(ct);
            return TemplateVersionView.From(entity);
        }, cancellationToken);
}
