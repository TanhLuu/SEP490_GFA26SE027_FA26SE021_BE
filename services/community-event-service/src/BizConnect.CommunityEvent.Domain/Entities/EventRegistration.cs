using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.Domain.Events;
public sealed class EventRegistration
{
    public Guid RegistrationId { get; set; }
    public Guid EventId { get; set; }
    public Guid AccountId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? MembershipId { get; set; }
    public EventRegistrationStatus Status { get; set; }
    public DateTimeOffset RegisteredAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public Guid? BillingInvoiceId { get; set; }
    public DateTimeOffset? HoldExpiresAt { get; set; }
    public long Version { get; set; }
}
