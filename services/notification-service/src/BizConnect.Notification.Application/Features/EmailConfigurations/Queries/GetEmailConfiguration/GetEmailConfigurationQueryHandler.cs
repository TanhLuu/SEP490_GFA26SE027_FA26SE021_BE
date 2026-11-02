using MediatR;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailConfiguration;

public sealed class GetEmailConfigurationQueryHandler(IEmailConfigurationStore store)
    : IRequestHandler<GetEmailConfigurationQuery, ConfigurationState>
{
    public async Task<ConfigurationState> Handle(GetEmailConfigurationQuery query, CancellationToken ct)
    {
        var current = await store.CurrentAsync(ct);
        return new(current is not null, current is null ? null : EmailConfigurationView.From(current));
    }
}
