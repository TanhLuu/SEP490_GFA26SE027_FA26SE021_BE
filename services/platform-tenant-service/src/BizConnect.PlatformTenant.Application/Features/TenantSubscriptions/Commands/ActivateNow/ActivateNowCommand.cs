using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.ActivateNow;

public sealed record ActivateNowCommand(Guid TenantId, Guid SubscriptionId,
    ActivateSubscriptionNowRequest Request) : ICommand<SubscriptionResponse>;

public sealed class ActivateNowCommandHandler(SubscriptionService service) : IRequestHandler<ActivateNowCommand, SubscriptionResponse>
{
    public Task<SubscriptionResponse> Handle(ActivateNowCommand request, CancellationToken ct) =>
        service.ActivateNowAsync(request.TenantId, request.SubscriptionId, request.Request, ct);
}
