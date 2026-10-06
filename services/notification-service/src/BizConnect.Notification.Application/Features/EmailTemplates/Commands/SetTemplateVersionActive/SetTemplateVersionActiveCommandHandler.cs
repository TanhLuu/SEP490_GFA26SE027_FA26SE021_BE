using BizConnect.Notification.Application.Administration;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Commands.SetTemplateVersionActive;

public sealed class SetTemplateVersionActiveCommandHandler(INotificationAdministration administration) : IRequestHandler<SetTemplateVersionActiveCommand, TemplateVersionView>
{
    public Task<TemplateVersionView> Handle(SetTemplateVersionActiveCommand request, CancellationToken cancellationToken)
        => administration.SetTemplateVersionActive(request.TemplateId, request.VersionId, request.Request, cancellationToken);
}
