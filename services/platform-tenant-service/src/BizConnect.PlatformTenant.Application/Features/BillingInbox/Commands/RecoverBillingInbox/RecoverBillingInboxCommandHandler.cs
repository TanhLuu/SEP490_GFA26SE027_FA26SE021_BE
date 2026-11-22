using MediatR;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.RecoverBillingInbox;
public sealed class RecoverBillingInboxCommandHandler(IBillingInboxRecovery transport) : IRequestHandler<RecoverBillingInboxCommand>
{
    public Task Handle(RecoverBillingInboxCommand r, CancellationToken ct) => transport.RecoverAsync(ct);
}
