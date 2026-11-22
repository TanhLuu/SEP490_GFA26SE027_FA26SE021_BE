using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Domain.Enums;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Commands.SetTemplateVersionActive;

public sealed class SetTemplateVersionActiveCommandHandler(IEmailTemplateStore store, TimeProvider clock)
    : IRequestHandler<SetTemplateVersionActiveCommand, TemplateVersionView>
{
    public Task<TemplateVersionView> Handle(SetTemplateVersionActiveCommand command, CancellationToken cancellationToken) =>
        store.InLockAsync(async ct =>
        {
            var template = await store.FindAsync(command.TemplateId, ct) ?? throw new AdminFault(404, "EMAIL_TEMPLATE_NOT_FOUND");
            if (template.Status != CatalogStatus.ACTIVE) throw new AdminFault(400, "EMAIL_TEMPLATE_INVALID");
            var target = await store.FindVersionAsync(command.TemplateId, command.VersionId, ct)
                ?? throw new AdminFault(404, "EMAIL_TEMPLATE_VERSION_NOT_FOUND");
            TemplatePolicy.Validate(template.Code, new(target.SubjectTemplate ?? "", target.BodyTemplate));
            var previous = await store.ActiveVersionAsync(command.TemplateId, ct);
            if (previous?.TemplateVersionId != command.Request.ExpectedActiveVersionId) throw new AdminFault(409, "CONCURRENCY_CONFLICT");
            if (previous?.TemplateVersionId == command.VersionId) return TemplateVersionView.From(target);
            // Only one version may be active: release the previous one before activating the target.
            if (previous is not null) { previous.IsActive = false; await store.SaveAsync(ct); }
            target.IsActive = true; target.ActivatedAt ??= clock.GetUtcNow();
            await store.SaveAsync(ct);
            return TemplateVersionView.From(target);
        }, cancellationToken);
}
