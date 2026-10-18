using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.BillingPayment.Infrastructure.Finance;

/// <summary>Repairs missing receipts for already verified and allocated payments; never changes payment evidence.</summary>
public sealed class AutomaticReceiptWorker(IServiceScopeFactory scopes, TimeProvider clock,
    ILogger<AutomaticReceiptWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var paused = new Dictionary<Guid, DateTimeOffset>();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var now = clock.GetUtcNow();
                foreach (var id in paused.Where(x => x.Value <= now).Select(x => x.Key).ToArray()) paused.Remove(id);
                var skip = paused.Keys.ToArray();
                (Guid Invoice, Guid Transaction)[] due;
                await using (var scope = scopes.CreateAsyncScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
                    var rows = await (from payment in db.PaymentTransactions.AsNoTracking()
                        join intent in db.PaymentIntents.AsNoTracking() on payment.PaymentIntentId equals intent.PaymentIntentId
                        join invoice in db.Invoices.AsNoTracking() on intent.InvoiceId equals invoice.InvoiceId
                        where payment.TransactionType == TransactionType.PAYMENT && payment.Status == PaymentTransactionStatus.SUCCEEDED &&
                            payment.VerifiedAt != null && payment.Amount > 0 && intent.Status == PaymentIntentStatus.SUCCEEDED &&
                            invoice.Status == InvoiceStatus.PAID && invoice.PaidAmount == invoice.TotalAmount &&
                            db.PaymentAllocations.Any(a => a.InvoiceId == invoice.InvoiceId && a.PaymentTransactionId == payment.PaymentTransactionId && a.AllocatedAmount == payment.Amount) &&
                            !db.Receipts.Any(r => r.PaymentTransactionId == payment.PaymentTransactionId) && !skip.Contains(payment.PaymentTransactionId)
                        orderby payment.CreatedAt, payment.PaymentTransactionId
                        select new { invoice.InvoiceId, payment.PaymentTransactionId }).Take(50).ToArrayAsync(stoppingToken);
                    due = rows.Select(x => (x.InvoiceId, x.PaymentTransactionId)).ToArray();
                }
                foreach (var item in due)
                {
                    await using var scope = scopes.CreateAsyncScope();
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    timeout.CancelAfter(TimeSpan.FromSeconds(10));
                    try
                    {
                        await scope.ServiceProvider.GetRequiredService<ReceiptService>()
                            .IssueAutomaticallyAsync(item.Invoice, item.Transaction, timeout.Token);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                    catch (Exception)
                    {
                        paused[item.Transaction] = clock.GetUtcNow().AddMinutes(5);
                        logger.LogWarning("Automatic receipt deferred. TransactionId={TransactionId}", item.Transaction);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception) { logger.LogWarning("Automatic receipt scan unavailable; next cycle retries."); }
            try { await Task.Delay(TimeSpan.FromMinutes(1), clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
