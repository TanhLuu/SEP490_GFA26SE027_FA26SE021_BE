using BizConnect.Notification.Application.Administration;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SetConfigurationActive;

public sealed class SetConfigurationActiveCommandHandler(INotificationAdministration administration) : IRequestHandler<SetConfigurationActiveCommand, EmailConfigurationView>
{
    public Task<EmailConfigurationView> Handle(SetConfigurationActiveCommand request, CancellationToken cancellationToken)
        => administration.SetConfigurationActive(request.Request, request.ActorId, request.Active, cancellationToken);
}
