using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.OutboxDelivery.Commands.PublishSupportNotice;
public sealed class PublishSupportNoticeCommandHandler(ISupportNoticeTransport transport) : IRequestHandler<PublishSupportNoticeCommand, bool>
{
    public Task<bool> Handle(PublishSupportNoticeCommand r, CancellationToken ct) => transport.SendOneAsync(ct);
}
