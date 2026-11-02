using BizConnect.CommunityEvent.Application.Features.Events.Commands.DispatchEventFee;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.GetCommittedRegistration;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.Infrastructure.External;
public sealed class ImmediateEventFeeInvoiceProvisioner(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<ImmediateEventFeeInvoiceProvisioner> logger) : IEventFeeInvoiceProvisioner
{
    public async Task<EventRegistrationDto> TryProvisionAsync(Guid tenantId, Guid requestId, EventRegistrationDto registration, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var seconds = int.TryParse(configuration["BillingEventFee:ImmediateInvoiceTimeoutSeconds"], out var configured) ? configured : 3;
        deadline.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(seconds, 1, 10)));
        try
        {
            // Independent scope: the admission transaction is already committed, and its tracked snapshot must not hide the new invoice.
            await using var scope = scopes.CreateAsyncScope();
            var sender = scope.ServiceProvider.GetRequiredService<MediatR.ISender>();
            await sender.Send(new BizConnect.CommunityEvent.Application.Features.Events.Commands.DispatchEventFee.DispatchEventFeeCommand(requestId), deadline.Token);
            return await sender.Send(new BizConnect.CommunityEvent.Application.Features.Events.Queries.GetCommittedRegistration.GetCommittedRegistrationQuery(tenantId, registration), deadline.Token);
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // No raw exception, credentials or payload in the log. The committed outbox retries this same invoice source.
            logger.LogWarning("Immediate event invoice unavailable; the committed request will be retried.");
            return registration;
        }
    }
}
