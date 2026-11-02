using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.RecordFailedPayment;
public sealed class RecordFailedPaymentCommandHandler(ITenantActivationStore store) : PaymentStateContext(store), IRequestHandler<RecordFailedPaymentCommand>
{
    public async Task Handle(RecordFailedPaymentCommand r, CancellationToken ct)
    {
        var payment = r.Payment;
        var serializedPayload = r.Payload;
        var receivedAt = r.ReceivedAt;
        var error = r.Error;
        store.Clear();
        var inbox = await store.InboxAsync(payment.EventId, true, CancellationToken.None);
        if (inbox?.Status == InboxMessageStatus.PROCESSED)
        {
            return;
        }

        if (inbox is null)
        {
            inbox = InboxMessage.Receive(payment.EventId, payment.SourceEventType, payment.SourceProducer, payment.SourceAggregateId is null ? "TenantSubscription" : "Invoice", payment.SourceAggregateId ?? payment.SubscriptionId, PayloadVersion, serializedPayload, payment.OccurredAt, receivedAt);
            store.Add(inbox);
        }
        else
        {
            EnsureSameInboxPayload(inbox, serializedPayload, payment);
        }

        inbox.MarkFailed(error.Length <= 2000 ? error : error[..2000]);
        await store.SaveAsync(CancellationToken.None);
    }
}
