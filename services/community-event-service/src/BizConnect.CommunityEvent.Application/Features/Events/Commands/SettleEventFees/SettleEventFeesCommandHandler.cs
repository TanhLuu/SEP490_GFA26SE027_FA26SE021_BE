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
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.SettleEventFees;
public sealed class SettleEventFeesCommandHandler(IAnnouncementDeliveryStore delivery, IEventBillingClient billing, IEventFeeOutcomeSender outcomes) : IRequestHandler<SettleEventFeesCommand, int>
{
    /// <summary>Confirms up to <paramref name = "batch"/> pending registrations whose invoice is PAID (or records VOID).</summary>
    public async Task<int> Handle(SettleEventFeesCommand command, CancellationToken ct)
    {
        var pending = await delivery.PendingFeesAsync(command.Batch, ct);
        var settled = 0;
        var unanswered = 0;
        foreach (var r in pending)
        {
            EventInvoiceRef? invoice;
            try
            {
                invoice = await billing.InvoiceAsync(r.TenantId, r.RegistrationId, ct);
                unanswered = 0;
            }
            catch (ExternalDependencyUnavailableException)
            {
                // One checkout PayOS cannot answer for must not hold back the fees other companies already paid.
                if (++unanswered == EventFeeSweep.MaxUnanswered)
                    throw;
                continue;
            }
            if (invoice is null || invoice.InvoiceId != r.BillingInvoiceId)
                continue;
            var notice = new EventFeeNotice(Guid.Empty, "", 1, r.TenantId, r.EventId, r.RegistrationId, r.AccountId, r.CompanyId, invoice.InvoiceId, r.RegisteredAt);
            if (await SettleAsync(notice, invoice, ct))
                settled++;
        }

        return settled;
    }

    private static Guid DeliveryId(string kind, Guid registration, Guid? invoice)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"billing-event-fee:{kind}:{registration:D}:{invoice:D}"));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash.AsSpan(0, 16));
    }

    private async Task<bool> SettleAsync(EventFeeNotice notice, EventInvoiceRef invoice, CancellationToken ct)
    {
        switch (invoice.Status)
        {
            case "PAID":
                await outcomes.SendAsync(new HandleEventFeePaymentVerifiedCommand(notice with { IntegrationEventId = DeliveryId("paid", notice.RegistrationId, invoice.InvoiceId), Kind = "EventFeePaymentVerified" }), ct);
                return true;
            case "VOID":
                await outcomes.SendAsync(new HandleEventFeePaymentFailedCommand(notice with { IntegrationEventId = DeliveryId("void", notice.RegistrationId, invoice.InvoiceId), Kind = "EventFeePaymentFailed" }), ct);
                return true;
            default:
                return false;
        }
    }
}
