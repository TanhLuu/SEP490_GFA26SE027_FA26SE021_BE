using BizConnect.Notification.Application.Administration;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailProviders;

public sealed class GetEmailProvidersQueryHandler(INotificationAdministration administration) : IRequestHandler<GetEmailProvidersQuery, ProviderView[]>
{
    public Task<ProviderView[]> Handle(GetEmailProvidersQuery request, CancellationToken cancellationToken)
        => administration.GetProviders(cancellationToken);
}
