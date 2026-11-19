using System.Text.Json;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

public sealed partial class PaymentSettlementTests
{
    [Fact]
    public async Task FailedFinancialOperationCannotLeakTrackedMutationsIntoALaterSave()
    {
        using var provider = new Provider();
        var intent = await Seed(provider);
        await using var api = Api(provider);
        using var scope = api.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IPaymentStore>();
        var db = scope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.InRequestAsync<bool>(Guid.NewGuid(), async () =>
        {
            await store.LockInvoiceAsync(intent.InvoiceId, default);
            var invoice = await store.InvoiceAsync(intent.InvoiceId, default);
            invoice!.Status = InvoiceStatus.VOID;
            throw new InvalidOperationException("Fixture failure after a local mutation");
        }, default));
        Assert.False(db.ChangeTracker.HasChanges());
        await db.SaveChangesAsync();
        Assert.Equal(InvoiceStatus.ISSUED, (await db.Invoices.SingleAsync(x => x.InvoiceId == intent.InvoiceId)).Status);
    }

    private sealed class WaitingClosure(PayOsPaymentState reply) : IPayOsClient
    {
        public readonly TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
        {
            Entered.TrySetResult();
            await Release.Task.WaitAsync(ct);
            return reply;
        }
        public Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct) => throw new NotSupportedException();
        public Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> VerifyWebhookAsync(PayOsDestination destination, JsonElement data, string signature, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task CancellationReleasesFinancialLocksWhileWaitingForProviderAndCannotOverwriteSettlement()
    {
        using var provider = new Provider();
        var intent = await Seed(provider);
        var code = long.Parse(intent.ProviderReference!);
        var waiting = new WaitingClosure(new(code, 10000, 0, "CANCELLED", null, null));
        await using var api = Api(provider, waiting);
        using var cancellationScope = api.Services.CreateScope();
        await using var read = fixture.Open();
        var invoice = await read.Invoices.AsNoTracking().SingleAsync(x => x.InvoiceId == intent.InvoiceId);
        var cancel = cancellationScope.ServiceProvider.GetRequiredService<PaymentCancellationActions>().CancelSourceAsync(
            invoice.TenantId, invoice.SourceId, invoice.InvoiceId, new(Guid.NewGuid(), "Concurrent cancellation fixture"), null, default);
        try
        {
            await waiting.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Null(cancellationScope.ServiceProvider.GetRequiredService<BillingPaymentDbContext>().Database.CurrentTransaction);
            using var paymentScope = api.Services.CreateScope();
            var paid = new PayOsPaymentState(code, 10000, 10000, "PAID", provider.Orders[code].Reference, provider.Orders[code].PaidAt);
            await paymentScope.ServiceProvider.GetRequiredService<PaymentSettlementActions>().SettleAsync(intent.ClientRequestId,
                VerifiedPayment.FromPayOs(Merchant, paid), false, default).WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally { waiting.Release.TrySetResult(); }
        await Assert.ThrowsAsync<BillingException>(() => cancel);
        await AssertSettled(intent);
        Assert.False(await read.InvoiceStatusHistories.AnyAsync(x => x.InvoiceId == invoice.InvoiceId && x.ToStatus == InvoiceStatus.VOID));
    }
}
