namespace BizConnect.CommunityEvent.Application.Events;

/// <summary>Attempts the committed invoice request immediately; the durable worker remains the fallback.</summary>
public interface IEventFeeInvoiceProvisioner
{
    Task<EventRegistrationDto> TryProvisionAsync(Guid tenantId, Guid requestId,
        EventRegistrationDto registration, CancellationToken ct);
}
