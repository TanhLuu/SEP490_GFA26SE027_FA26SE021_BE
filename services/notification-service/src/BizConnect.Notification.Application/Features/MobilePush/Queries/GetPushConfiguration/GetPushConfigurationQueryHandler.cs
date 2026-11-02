using MediatR;

namespace BizConnect.Notification.Application.Features.MobilePush.Queries.GetPushConfiguration;

public sealed class GetPushConfigurationQueryHandler(IFcmRuntimeConfigurationSource configuration) : IRequestHandler<GetPushConfigurationQuery, bool>
{
    public async Task<bool> Handle(GetPushConfigurationQuery query, CancellationToken ct) => (await configuration.GetStateAsync(ct)).Enabled;
}
