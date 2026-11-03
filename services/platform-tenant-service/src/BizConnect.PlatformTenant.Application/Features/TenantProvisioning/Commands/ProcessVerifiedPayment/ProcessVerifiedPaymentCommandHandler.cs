using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.ProcessVerifiedPayment;
public sealed class ProcessVerifiedPaymentCommandHandler(ITenantActivationStore store, IActivationSessionStore sessions, ISender mediator) : PaymentStateContext(store), IRequestHandler<ProcessVerifiedPaymentCommand, VerifiedPaymentPersistenceResult>
{
    public async Task<VerifiedPaymentPersistenceResult> Handle(ProcessVerifiedPaymentCommand r, CancellationToken cancellationToken)
    {
        var payment = r.Payment;
        var serializedPayload = r.Payload;
        var receivedAt = r.ReceivedAt;
        var shouldRecordFailure = false;
        var databaseFailure = false;
        try
        {
            return await sessions.InTransactionAsync(async () =>
            {
                var inbox = await store.InboxAsync(payment.EventId, true, cancellationToken);
                if (inbox is not null)
                {
                    EnsureSameInboxPayload(inbox, serializedPayload, payment);
                    if (inbox.Status == InboxMessageStatus.PROCESSED)
                    {
                        var duplicateState = await LoadPaymentStateAsync(payment.TenantId, payment.SubscriptionId, cancellationToken);
                        return new VerifiedPaymentPersistenceResult(duplicateState.Tenant, duplicateState.Subscription, WasDuplicateEvent: true, WasAlreadyHandled: true);
                    }

                    if (inbox.Status == InboxMessageStatus.PENDING)
                    {
                        throw new ConflictException($"Payment event '{payment.EventId}' is already being processed.");
                    }

                    inbox.BeginRetry();
                }
                else
                {
                    inbox = InboxMessage.Receive(payment.EventId, payment.SourceEventType, payment.SourceProducer, payment.SourceAggregateId is null ? "TenantSubscription" : "Invoice", payment.SourceAggregateId ?? payment.SubscriptionId, PayloadVersion, serializedPayload, payment.OccurredAt, receivedAt);
                    store.Add(inbox);
                }

                shouldRecordFailure = true;
                var state = await LoadPaymentStateWithLockAsync(payment.TenantId, payment.SubscriptionId, cancellationToken);
                var subscription = state.Subscription;
                if (subscription.Operation != SubscriptionOperation.INITIAL)
                {
                    if (state.Tenant.Status is TenantStatus.CLOSING or TenantStatus.CLOSED)
                        throw new ConflictException("Payments cannot be applied to a closing or closed Tenant.");
                    var changed = subscription.ConfirmVerifiedPayment(payment.InvoiceId, payment.VerifiedAt);
                    var immediate = (await mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Queries.ReadImmediateInstructions.ReadImmediateInstructionsQuery([subscription.SubscriptionId]), cancellationToken)).Contains(subscription.SubscriptionId);
                    if (immediate && state.Tenant.Status == TenantStatus.ACTIVE && subscription.Status == TenantSubscriptionStatus.PENDING_PAYMENT)
                        BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.SubscriptionImmediateChangeRules.Apply(state.Tenant, subscription, receivedAt);
                    // Legacy scheduled terms/renewals keep their dates. Suspended tenants are retried by the transition worker.
                    inbox.MarkProcessed(receivedAt);
                    await store.SaveAsync(cancellationToken);
                    return new VerifiedPaymentPersistenceResult(state.Tenant, subscription, false, !changed);
                }

                var paymentChanged = subscription.ConfirmVerifiedPayment(payment.InvoiceId, payment.VerifiedAt);
                if (subscription.Status is TenantSubscriptionStatus.ACTIVE or TenantSubscriptionStatus.EXPIRED or TenantSubscriptionStatus.CANCELLED)
                {
                    if (state.Tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED) || paymentChanged)
                    {
                        throw new ConflictException("Active subscription state is inconsistent with its Tenant or invoice.");
                    }

                    inbox.MarkProcessed(receivedAt);
                    await store.SaveAsync(cancellationToken);
                    return new VerifiedPaymentPersistenceResult(state.Tenant, subscription, WasDuplicateEvent: false, WasAlreadyHandled: true);
                }

                var startedProvisioning = false;
                if (state.Tenant.Status == TenantStatus.PENDING)
                {
                    startedProvisioning = state.Tenant.StartProvisioning(payment.VerifiedAt);
                }
                else if (state.Tenant.Status == TenantStatus.PROVISIONING)
                {
                    if (paymentChanged)
                    {
                        throw new ConflictException("A provisioning Tenant cannot accept a newly associated invoice.");
                    }
                }
                else
                {
                    throw new ConflictException($"Verified payment cannot be applied while Tenant status is {state.Tenant.Status}.");
                }

                inbox.MarkProcessed(receivedAt);
                await store.SaveAsync(cancellationToken);
                return new VerifiedPaymentPersistenceResult(state.Tenant, subscription, WasDuplicateEvent: false, WasAlreadyHandled: !startedProvisioning);
            }, cancellationToken, async exception =>
            {
                databaseFailure = true;
                await RecordInboxFailureAsync(payment, serializedPayload, receivedAt, exception.Message);
                throw new ConflictException("Payment verification changed concurrently.", exception);
            }, async exception =>
            {
                databaseFailure = true;
                var duplicate = await TryLoadConcurrentDuplicateAsync(payment, serializedPayload, cancellationToken);
                if (duplicate is not null)
                    return duplicate;
                await RecordInboxFailureAsync(payment, serializedPayload, receivedAt, exception.Message);
                throw new ConflictException("Payment event conflicts with current onboarding data.", exception);
            });
        }
        catch (DomainValidationException exception)when (!databaseFailure)
        {
            if (shouldRecordFailure)
                await RecordInboxFailureAsync(payment, serializedPayload, receivedAt, exception.Message);
            throw new ConflictException(exception.Message, exception);
        }
        catch (Exception exception)when (!databaseFailure)
        {
            if (shouldRecordFailure)
                await RecordInboxFailureAsync(payment, serializedPayload, receivedAt, exception.Message);
            throw;
        }
    }

    private async Task<VerifiedPaymentPersistenceResult?> TryLoadConcurrentDuplicateAsync(PlatformSubscriptionPaymentVerified payment, string serializedPayload, CancellationToken cancellationToken)
    {
        store.Clear();
        var inbox = await store.InboxAsync(payment.EventId, false, cancellationToken);
        if (inbox is null || inbox.Status != InboxMessageStatus.PROCESSED)
        {
            return null;
        }

        EnsureSameInboxPayload(inbox, serializedPayload, payment);
        var state = await LoadPaymentStateAsync(payment.TenantId, payment.SubscriptionId, cancellationToken);
        return new VerifiedPaymentPersistenceResult(state.Tenant, state.Subscription, WasDuplicateEvent: true, WasAlreadyHandled: true);
    }

    private Task RecordInboxFailureAsync(PlatformSubscriptionPaymentVerified payment, string payload, DateTimeOffset at, string error) => mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.RecordFailedPayment.RecordFailedPaymentCommand(payment, payload, at, error), CancellationToken.None);
}
