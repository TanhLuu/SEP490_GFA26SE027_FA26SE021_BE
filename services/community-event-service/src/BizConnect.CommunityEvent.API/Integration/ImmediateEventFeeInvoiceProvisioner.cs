using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.API.Integration;

public sealed class ImmediateEventFeeInvoiceProvisioner(IServiceScopeFactory scopes, IConfiguration configuration,
    ILogger<ImmediateEventFeeInvoiceProvisioner> logger) : IEventFeeInvoiceProvisioner
{
    public async Task<EventRegistrationDto> TryProvisionAsync(Guid tenantId, Guid requestId,
        EventRegistrationDto registration, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var seconds = int.TryParse(configuration["BillingEventFee:ImmediateInvoiceTimeoutSeconds"], out var configured)
            ? configured : 3;
        deadline.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(seconds, 1, 10)));
        try
        {
            // Independent scope: the admission transaction is already committed, and its tracked snapshot must not hide the new invoice.
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<EventFeeDispatcher>().DispatchRequestAsync(requestId, deadline.Token);
            var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
            var current = await (from r in db.EventRegistrations.AsNoTracking()
                join e in db.Events.AsNoTracking() on r.EventId equals e.EventId
                where e.TenantId == tenantId && r.EventId == registration.EventId && r.RegistrationId == registration.RegistrationId
                    && r.AccountId == registration.AccountId && r.CompanyId == registration.CompanyId
                select r).SingleOrDefaultAsync(deadline.Token);
            return current is null ? registration : EventRegistrationDto.From(current);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            // No raw exception, credentials or payload in the log. The committed outbox retries this same invoice source.
            logger.LogWarning("Immediate event invoice unavailable; the committed request will be retried.");
            return registration;
        }
    }
}
