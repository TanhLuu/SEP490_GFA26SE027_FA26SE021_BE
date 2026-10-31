using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class TenantActivationRepository(PlatformTenantDbContext dbContext)
    : ITenantActivationRepository
{
    private const int PayloadVersion = 1;

    public async Task<VerifiedPaymentPersistenceResult> ProcessVerifiedPaymentAsync(
        PlatformSubscriptionPaymentVerified payment,
        string serializedPayload,
        DateTimeOffset receivedAt,
        CancellationToken cancellationToken)
    {
        var shouldRecordFailure = false;
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var inbox = await dbContext.InboxMessages.SingleOrDefaultAsync(
                message => message.EventId == payment.EventId,
                cancellationToken);
            if (inbox is not null)
            {
                EnsureSameInboxPayload(inbox, serializedPayload, payment);
                if (inbox.Status == InboxMessageStatus.PROCESSED)
                {
                    var duplicateState = await LoadPaymentStateAsync(
                        payment.TenantId,
                        payment.SubscriptionId,
                        cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                    return new VerifiedPaymentPersistenceResult(
                        duplicateState.Tenant,
                        duplicateState.Subscription,
                        WasDuplicateEvent: true,
                        WasAlreadyHandled: true);
                }

                if (inbox.Status == InboxMessageStatus.PENDING)
                {
                    throw new ConflictException(
                        $"Payment event '{payment.EventId}' is already being processed.");
                }

                inbox.BeginRetry();
            }
            else
            {
                inbox = InboxMessage.Receive(
                    payment.EventId,
                    payment.SourceEventType,
                    payment.SourceProducer,
                    payment.SourceAggregateId is null ? "TenantSubscription" : "Invoice",
                    payment.SourceAggregateId ?? payment.SubscriptionId,
                    PayloadVersion,
                    serializedPayload,
                    payment.OccurredAt,
                    receivedAt);
                dbContext.InboxMessages.Add(inbox);
            }

            shouldRecordFailure = true;
            var state = await LoadPaymentStateWithLockAsync(
                payment.TenantId,
                payment.SubscriptionId,
                cancellationToken);
            var subscription = state.Subscription;
            if (subscription.Operation != SubscriptionOperation.INITIAL)
            {
                if (state.Tenant.Status is TenantStatus.CLOSING or TenantStatus.CLOSED)
                    throw new ConflictException("Payments cannot be applied to a closing or closed Tenant.");
                var changed = subscription.ConfirmVerifiedPayment(payment.InvoiceId, payment.VerifiedAt);
                var immediate = (await SubscriptionImmediateChange.InstructionsAsync(dbContext, [subscription.SubscriptionId], cancellationToken))
                    .Contains(subscription.SubscriptionId);
                if (immediate && state.Tenant.Status == TenantStatus.ACTIVE && subscription.Status == TenantSubscriptionStatus.PENDING_PAYMENT)
                    SubscriptionImmediateChange.Apply(state.Tenant, subscription, receivedAt);
                // Legacy scheduled terms/renewals keep their dates. Suspended tenants are retried by the transition worker.
                inbox.MarkProcessed(receivedAt);
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new VerifiedPaymentPersistenceResult(state.Tenant, subscription, false, !changed);
            }
            var paymentChanged = subscription.ConfirmVerifiedPayment(
                payment.InvoiceId,
                payment.VerifiedAt);

            if (subscription.Status is TenantSubscriptionStatus.ACTIVE or TenantSubscriptionStatus.EXPIRED or TenantSubscriptionStatus.CANCELLED)
            {
                if (state.Tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED) || paymentChanged)
                {
                    throw new ConflictException(
                        "Active subscription state is inconsistent with its Tenant or invoice.");
                }

                inbox.MarkProcessed(receivedAt);
                await dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new VerifiedPaymentPersistenceResult(
                    state.Tenant,
                    subscription,
                    WasDuplicateEvent: false,
                    WasAlreadyHandled: true);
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
                    throw new ConflictException(
                        "A provisioning Tenant cannot accept a newly associated invoice.");
                }
            }
            else
            {
                throw new ConflictException(
                    $"Verified payment cannot be applied while Tenant status is {state.Tenant.Status}.");
            }

            inbox.MarkProcessed(receivedAt);
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new VerifiedPaymentPersistenceResult(
                state.Tenant,
                subscription,
                WasDuplicateEvent: false,
                WasAlreadyHandled: !startedProvisioning);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            await RecordInboxFailureAsync(payment, serializedPayload, receivedAt, exception.Message);
            throw new ConflictException("Payment verification changed concurrently.", exception);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            var duplicate = await TryLoadConcurrentDuplicateAsync(
                payment,
                serializedPayload,
                cancellationToken);
            if (duplicate is not null)
            {
                return duplicate;
            }

            await RecordInboxFailureAsync(payment, serializedPayload, receivedAt, exception.Message);
            throw new ConflictException("Payment event conflicts with current onboarding data.", exception);
        }
        catch (DomainValidationException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            if (shouldRecordFailure)
            {
                await RecordInboxFailureAsync(payment, serializedPayload, receivedAt, exception.Message);
            }

            throw new ConflictException(exception.Message, exception);
        }
        catch (Exception exception) when (exception is NotFoundException or ConflictException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            if (shouldRecordFailure)
            {
                await RecordInboxFailureAsync(payment, serializedPayload, receivedAt, exception.Message);
            }

            throw;
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            if (shouldRecordFailure)
            {
                await RecordInboxFailureAsync(payment, serializedPayload, receivedAt, exception.Message);
            }

            throw;
        }
    }

    public async Task<TenantActivationPersistenceResult> CompleteProvisioningAsync(
        Guid tenantId,
        DateTimeOffset completedAt,
        CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenant = await LoadTenantWithLockAsync(tenantId, cancellationToken)
                ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
            var subscription = tenant.Subscriptions
                .SingleOrDefault(item => item.Operation == SubscriptionOperation.INITIAL && item.Status != TenantSubscriptionStatus.CANCELLED)
                ?? throw new ConflictException("Tenant has no subscription to activate.");

            if (tenant.Status == TenantStatus.ACTIVE)
            {
                if (tenant.ActivatedAt is null)
                {
                    throw new ConflictException(
                        "Tenant activation state is inconsistent with its subscription.");
                }

                await transaction.CommitAsync(cancellationToken);
                return new TenantActivationPersistenceResult(
                    tenant,
                    subscription,
                    WasAlreadyActive: true);
            }

            if (tenant.Status != TenantStatus.PROVISIONING)
            {
                throw new ConflictException(
                    $"Provisioning cannot be completed while Tenant status is {tenant.Status}.");
            }

            if (tenant.Profile is null)
            {
                throw new ConflictException("TenantProfile is required before activation.");
            }

            if (!await BizConnect.PlatformTenant.Infrastructure.Identity.AssociationLegalRules.ApprovedAsync(dbContext, tenantId, cancellationToken))
            {
                throw new ConflictException("The association's legal dossier must be approved before activation.", "LEGAL_VERIFICATION_REQUIRED");
            }

            if (subscription.Status != TenantSubscriptionStatus.PENDING_PAYMENT
                || !subscription.BillingInvoiceId.HasValue)
            {
                throw new ConflictException(
                    "A verified pending subscription is required before activation.");
            }

            var preparationCompleted = await dbContext.OutboxMessages.AnyAsync(
                message => message.EventType
                    == IntegrationEventTypes.AssociationAdminAccessPreparationRequested
                    && message.AggregateId == tenantId
                    && message.Status == OutboxMessageStatus.PUBLISHED,
                cancellationToken);
            if (!preparationCompleted)
            {
                throw new ConflictException(
                    "Association administrator access preparation has not completed.");
            }

            subscription.Activate(completedAt, subscription.PlanVersion.BillingPeriod);
            tenant.Activate(completedAt);
            var administratorAccountId = await GetAdministratorCandidateAsync(
                tenantId,
                cancellationToken);
            AddIamOutboxMessage(
                IntegrationEventTypes.AssociationAdminAccessActivationRequested,
                administratorAccountId,
                tenantId,
                completedAt, tenant.Version);

            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new TenantActivationPersistenceResult(
                tenant,
                subscription,
                WasAlreadyActive: false);
        }
        catch (DomainValidationException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ConflictException(exception.Message, exception);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ConflictException("Tenant activation changed concurrently.", exception);
        }
        catch (DbUpdateException exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw new ConflictException("Tenant activation conflicts with current data.", exception);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private async Task<(Tenant Tenant, TenantSubscription Subscription)> LoadPaymentStateWithLockAsync(
        Guid tenantId,
        Guid subscriptionId,
        CancellationToken cancellationToken)
    {
        var tenant = await LoadTenantWithLockAsync(tenantId, cancellationToken)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var subscription = tenant.Subscriptions.SingleOrDefault(
            item => item.SubscriptionId == subscriptionId);
        if (subscription is null)
        {
            var ownerTenantId = await dbContext.TenantSubscriptions
                .Where(item => item.SubscriptionId == subscriptionId)
                .Select(item => (Guid?)item.TenantId)
                .SingleOrDefaultAsync(cancellationToken);
            if (ownerTenantId.HasValue)
            {
                throw new ConflictException(
                    "Subscription does not belong to the supplied Tenant.");
            }

            throw new NotFoundException($"Subscription '{subscriptionId}' was not found.");
        }

        if (subscription.PlanVersion is null)
        {
            throw new NotFoundException(
                $"PlanVersion '{subscription.PlanVersionId}' was not found.");
        }

        return (tenant, subscription);
    }

    private async Task<(Tenant Tenant, TenantSubscription Subscription)> LoadPaymentStateAsync(
        Guid tenantId,
        Guid subscriptionId,
        CancellationToken cancellationToken)
    {
        var tenant = await dbContext.Tenants
            .AsNoTracking()
            .Include(item => item.Subscriptions)
            .SingleOrDefaultAsync(item => item.TenantId == tenantId, cancellationToken)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var subscription = tenant.Subscriptions.SingleOrDefault(
            item => item.SubscriptionId == subscriptionId)
            ?? throw new NotFoundException($"Subscription '{subscriptionId}' was not found.");
        return (tenant, subscription);
    }

    private async Task<Tenant?> LoadTenantWithLockAsync(
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        IQueryable<Tenant> query = dbContext.Tenants;
        if (dbContext.Database.IsNpgsql())
        {
            query = dbContext.Tenants.FromSqlInterpolated(
                $"SELECT * FROM tenants WHERE tenant_id = {tenantId} FOR UPDATE");
        }

        return await query
            .Include(tenant => tenant.Profile)
            .Include(tenant => tenant.Subscriptions)
                .ThenInclude(subscription => subscription.PlanVersion)
            .Include(tenant => tenant.StatusHistory)
            .AsSplitQuery()
            .SingleOrDefaultAsync(tenant => tenant.TenantId == tenantId, cancellationToken);
    }

    private async Task<Guid> GetAdministratorCandidateAsync(
        Guid tenantId,
        CancellationToken cancellationToken) =>
        await dbContext.AssociationRegistrations
            .Where(registration => registration.ApprovedTenantId == tenantId)
            .Select(registration => (Guid?)registration.SubmittedByAccountId)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new ConflictException(
            "The approved registration and administrator candidate could not be resolved.");

    private void AddIamOutboxMessage(
        string eventType,
        Guid accountId,
        Guid tenantId,
        DateTimeOffset occurredAt, long lifecycleVersion)
    {
        dbContext.OutboxMessages.Add(AssociationAdminAccessRequest.Create(eventType, accountId, tenantId, occurredAt, lifecycleVersion));
    }

    private static void EnsureSameInboxPayload(InboxMessage inbox, string serializedPayload, PlatformSubscriptionPaymentVerified payment)
    {
        if (inbox.EventType != payment.SourceEventType || inbox.ProducerService != payment.SourceProducer
            || inbox.PayloadVersion != PayloadVersion
            || !System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(inbox.Payload),
                System.Text.Json.Nodes.JsonNode.Parse(serializedPayload)))
        {
            throw new ConflictException(
                $"EventId '{inbox.EventId}' was already used with a different payload.");
        }
    }

    private async Task<VerifiedPaymentPersistenceResult?> TryLoadConcurrentDuplicateAsync(
        PlatformSubscriptionPaymentVerified payment,
        string serializedPayload,
        CancellationToken cancellationToken)
    {
        dbContext.ChangeTracker.Clear();
        var inbox = await dbContext.InboxMessages.AsNoTracking().SingleOrDefaultAsync(
            message => message.EventId == payment.EventId,
            cancellationToken);
        if (inbox is null || inbox.Status != InboxMessageStatus.PROCESSED)
        {
            return null;
        }

        EnsureSameInboxPayload(inbox, serializedPayload, payment);
        var state = await LoadPaymentStateAsync(
            payment.TenantId,
            payment.SubscriptionId,
            cancellationToken);
        return new VerifiedPaymentPersistenceResult(
            state.Tenant,
            state.Subscription,
            WasDuplicateEvent: true,
            WasAlreadyHandled: true);
    }

    private async Task RecordInboxFailureAsync(
        PlatformSubscriptionPaymentVerified payment,
        string serializedPayload,
        DateTimeOffset receivedAt,
        string error)
    {
        dbContext.ChangeTracker.Clear();
        var inbox = await dbContext.InboxMessages.SingleOrDefaultAsync(
            message => message.EventId == payment.EventId,
            CancellationToken.None);
        if (inbox?.Status == InboxMessageStatus.PROCESSED)
        {
            return;
        }

        if (inbox is null)
        {
            inbox = InboxMessage.Receive(
                payment.EventId,
                payment.SourceEventType,
                payment.SourceProducer,
                payment.SourceAggregateId is null ? "TenantSubscription" : "Invoice",
                payment.SourceAggregateId ?? payment.SubscriptionId,
                PayloadVersion,
                serializedPayload,
                payment.OccurredAt,
                receivedAt);
            dbContext.InboxMessages.Add(inbox);
        }
        else
        {
            EnsureSameInboxPayload(inbox, serializedPayload, payment);
        }

        inbox.MarkFailed(error.Length <= 2000 ? error : error[..2000]);
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }
}
