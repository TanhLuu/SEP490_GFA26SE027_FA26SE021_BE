using BizConnect.CommunityEvent.Domain.Rules;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.DispatchEventFee;
public sealed class DispatchEventFeeCommandHandler(IAnnouncementDeliveryStore delivery, IEventRegistrationStore registrations, IEventBillingClient billing, IOutboxStore outbox, TimeProvider clock) : IRequestHandler<DispatchEventFeeCommand, bool>
{
    public Task<bool> Handle(DispatchEventFeeCommand command, CancellationToken ct) => delivery.WithFeeRequestAsync(clock.GetUtcNow(), command.RequestId, 10, async message =>
    {
        if (message is null)
            return false;
        try
        {
            await InvoiceAsync(message, ct);
            OutboxMessageRules.MarkPublished(message, clock.GetUtcNow());
        }
        catch (OperationCanceledException)when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception error)
        {
            OutboxMessageRules.MarkFailed(message, error is ExternalDependencyUnavailableException ? "BILLING_UNAVAILABLE" : "EVENT_FEE_INVOICE_FAILED");
        }

        return true;
    }, ct);
    private sealed record RequestedFact(Guid EventId, Guid RegistrationId, Guid TenantId, Guid AccountId, Guid CompanyId, DateTimeOffset OccurredAt);
    private async Task InvoiceAsync(OutboxMessage message, CancellationToken ct)
    {
        var fact = JsonSerializer.Deserialize<RequestedFact>(message.Payload) ?? throw new ArgumentException("Invalid event fee request.");
        // This is the same event lock used by cancellation and registration changes. Invoice creation cannot arrive after cancellation.
        var e = await delivery.LockFeeEventAsync(fact.TenantId, fact.EventId, ct) ?? throw new ArgumentException("Unknown event.");
        var registration = await registrations.RegistrationByIdAsync(fact.EventId, fact.RegistrationId, ct);
        if (registration is null || registration.Status != EventRegistrationStatus.PENDING_PAYMENT || e.Status is EventStatus.CANCELLING or EventStatus.CANCELLED or EventStatus.COMPLETED)
            return;
        var now = clock.GetUtcNow();
        var due = registration.HoldExpiresAt ?? new[]
        {
            registration.RegisteredAt.AddMinutes(15),
            e.StartsAt
        }.Min();
        if (due <= now)
            return;
        var invoice = await billing.CreateInvoiceAsync(fact.TenantId, fact.EventId, e.Title, fact.RegistrationId, fact.CompanyId, due, EventRules.Fee(e.PaymentRequired, e.FeeAmount) ?? throw new ArgumentException("Paid event required."), ct);
        var previousStatus = registration.Status;
        if (invoice is null)
            EventRegistrationRules.CancelFailedPayment(registration, now);
        else
        {
            EventRegistrationRules.RecordInvoice(registration, invoice.InvoiceId);
            if (invoice.Status == "PAID")
                EventRegistrationRules.ConfirmVerifiedPayment(registration, e, invoice.InvoiceId, await registrations.OccupiedAsync(e.EventId, ct));
        }

        if (previousStatus != registration.Status)
            outbox.Append(CommunityLifecycleMessages.Registration(e, registration, now));
    }
}
