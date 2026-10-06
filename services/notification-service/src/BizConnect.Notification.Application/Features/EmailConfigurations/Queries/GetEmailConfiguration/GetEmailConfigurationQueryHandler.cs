using BizConnect.Notification.Application.Administration;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailConfiguration;

public sealed class GetEmailConfigurationQueryHandler(INotificationAdministration administration) : IRequestHandler<GetEmailConfigurationQuery, ConfigurationState>
{
    public Task<ConfigurationState> Handle(GetEmailConfigurationQuery request, CancellationToken cancellationToken)
        => administration.GetConfiguration(cancellationToken);
}
