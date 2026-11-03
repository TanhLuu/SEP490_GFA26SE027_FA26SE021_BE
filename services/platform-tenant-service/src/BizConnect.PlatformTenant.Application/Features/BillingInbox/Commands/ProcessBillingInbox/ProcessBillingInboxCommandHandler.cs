using MediatR;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox;
public sealed class ProcessBillingInboxCommandHandler(IBillingInboxTransport transport) : IRequestHandler<ProcessBillingInboxCommand>
{
    public async Task Handle(ProcessBillingInboxCommand r, CancellationToken ct)
    {
        try
        {
            await transport.ProcessAsync(r.Payload, ct);
        }
        catch (Exception error)when (error is HttpRequestException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            await transport.RecordRetryAsync(r.Payload, ct);
        }
    }
}
