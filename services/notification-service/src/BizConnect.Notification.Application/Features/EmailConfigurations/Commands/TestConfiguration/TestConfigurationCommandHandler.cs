using BizConnect.Notification.Application.Administration;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.TestConfiguration;

public sealed class TestConfigurationCommandHandler(INotificationAdministration administration) : IRequestHandler<TestConfigurationCommand, ValidationView>
{
    public Task<ValidationView> Handle(TestConfigurationCommand request, CancellationToken cancellationToken)
        => administration.ValidateConfiguration(cancellationToken);
}
