using Microsoft.EntityFrameworkCore;

using BizConnect.PlatformTenant.Application.Common;

using System.Text.Json;

using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;

using Microsoft.Extensions.DependencyInjection;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;
public sealed class BillingInboxRecovery(PlatformTenantDbContext db, IServiceScopeFactory scopes, TimeProvider clock) : IBillingInboxRecovery
{
    public async Task RecoverAsync(CancellationToken ct)
    {
        var rows = await db.InboxMessages.AsNoTracking().Where(x => x.EventType == BillingInvoiceEnvelope.Type && x.ProducerService == "billing-payment-service" && x.Status == InboxMessageStatus.FAILED
            && (x.RetryCount < UnappliedPaymentStore.NoAutomaticRetry || x.LastError!.Contains(UnappliedPaymentStore.Deferred) && !x.LastError.StartsWith(UnappliedPaymentStore.Settled))).OrderBy(x => x.ReceivedAt).Take(50).ToArrayAsync(ct);
        foreach (var row in rows)
        {
            // The automatic attempts ran out while Billing or the database was unavailable.
            if (row.RetryCount >= UnappliedPaymentStore.NoAutomaticRetry)
            {
                await RequireReviewAsync(row, ct);
                continue;
            }

            try
            {
                using var metadata = JsonDocument.Parse(row.LastError ?? "{}");
                if (!metadata.RootElement.TryGetProperty("nextAttemptAt", out var next) || !next.TryGetDateTimeOffset(out var at) || at > clock.GetUtcNow())
                    continue;
                var envelope = JsonSerializer.Deserialize<BillingInvoiceEnvelope>(row.Payload, BillingInvoiceEnvelope.Json)!;
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<MediatR.IMediator>().Send(new BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox.ProcessBillingInboxCommand(JsonSerializer.Serialize(envelope, BillingInvoiceEnvelope.Json)), ct);
            }
            catch (Exception error)when (BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox.ProcessBillingInboxCommandHandler.IsPermanent(error))
            {
                await RequireReviewAsync(row, ct);
            }
            catch (OperationCanceledException)when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // The retry itself could not be recorded: count the attempt and push the next one back, so one failing
                // event neither stops the others in this pass nor is retried without limit.
                var attempt = row.RetryCount + 1;
                var next = JsonSerializer.Serialize(new { code = UnappliedPaymentStore.Deferred, nextAttemptAt = clock.GetUtcNow().AddSeconds(Math.Min(300, 2 * Math.Pow(2, Math.Min(attempt, 8)))) });
                try
                {
                    await db.InboxMessages.Where(x => x.EventId == row.EventId && x.Status == InboxMessageStatus.FAILED && x.RetryCount == row.RetryCount)
                        .ExecuteUpdateAsync(s => s.SetProperty(x => x.RetryCount, attempt).SetProperty(x => x.LastError, next), ct);
                }
                catch (Exception failure)when (failure is not OperationCanceledException || !ct.IsCancellationRequested)
                {
                    return; // The database is unavailable: the next pass tries again.
                }
            }
        }
    }

    /// <summary>Leaves the event to the platform. One a person applied, settled or already found unusable meanwhile stays as
    /// they left it, without another notice. While somebody is handling it the next pass decides, from what they left.</summary>
    private async Task RequireReviewAsync(InboxMessage row, CancellationToken ct)
    {
        await using var lease = await BillingInboxLease.TryAcquireAsync(db, row.EventId, ct);
        if (lease is null)
            return;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var marked = await db.InboxMessages.Where(x => x.EventId == row.EventId && x.Status == InboxMessageStatus.FAILED
                && (x.LastError == null || x.LastError != UnappliedPaymentStore.RequiresReview && !x.LastError.StartsWith(UnappliedPaymentStore.Settled)))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RetryCount, UnappliedPaymentStore.NoAutomaticRetry).SetProperty(x => x.LastError, UnappliedPaymentStore.RequiresReview), ct);
        // Money the platform received but could not apply is never dropped silently: the Super Admins are told.
        if (marked == 1 && UnappliedPaymentStore.PaidSubscription(row.Payload) is { } paid)
        {
            db.OutboxMessages.Add(PaymentReviewNotice.Create(paid.TenantId, row.EventId, clock.GetUtcNow()));
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
    }
}
