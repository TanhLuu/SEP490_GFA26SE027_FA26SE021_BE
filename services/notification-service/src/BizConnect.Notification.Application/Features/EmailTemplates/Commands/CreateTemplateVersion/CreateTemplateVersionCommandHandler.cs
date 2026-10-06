using BizConnect.Notification.Application.Administration;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Commands.CreateTemplateVersion;

public sealed class CreateTemplateVersionCommandHandler(INotificationAdministration administration) : IRequestHandler<CreateTemplateVersionCommand, TemplateVersionView>
{
    public Task<TemplateVersionView> Handle(CreateTemplateVersionCommand request, CancellationToken cancellationToken)
        => administration.CreateTemplateVersion(request.TemplateId, request.Request, cancellationToken);
}
