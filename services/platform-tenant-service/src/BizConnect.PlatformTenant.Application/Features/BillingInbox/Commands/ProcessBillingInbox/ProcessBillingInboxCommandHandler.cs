using MediatR;

using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox;
/// <summary>Processes one Billing event. An event that is wrong (invalid, conflicting or unreadable) is rejected; any other
/// failure, a dependency or a database blip alike, is recorded for a durable retry, so the broker message can be
/// acknowledged instead of ending in a dead-letter queue nobody replays.</summary>
public sealed class ProcessBillingInboxCommandHandler(IBillingInboxTransport transport) : IRequestHandler<ProcessBillingInboxCommand>
{
    public async Task Handle(ProcessBillingInboxCommand r, CancellationToken ct)
    {
        try
        {
            await transport.ProcessAsync(r.Payload, ct);
        }
        catch (Exception error) when (!IsPermanent(error) && !(error is OperationCanceledException && ct.IsCancellationRequested))
        {
            await transport.RecordRetryAsync(r.Payload, ct);
        }
    }

    public static bool IsPermanent(Exception error) =>
        error is JsonException or ApplicationValidationException or ConflictException or DomainValidationException;
}
