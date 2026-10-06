using BizConnect.Notification.Application.Administration;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SaveConfiguration;

public sealed class SaveConfigurationCommandHandler(INotificationAdministration administration) : IRequestHandler<SaveConfigurationCommand, EmailConfigurationView>
{
    public Task<EmailConfigurationView> Handle(SaveConfigurationCommand request, CancellationToken cancellationToken)
        => administration.SaveConfiguration(request.Request, request.ActorId, cancellationToken);
}
