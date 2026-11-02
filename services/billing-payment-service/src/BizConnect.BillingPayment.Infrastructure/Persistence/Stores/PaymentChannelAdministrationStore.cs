using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class PaymentChannelAdministrationStore(BillingPaymentDbContext db) : IPaymentChannelAdministrationStore
{
    public async Task<IReadOnlyList<PaymentChannel>> ListAsync(CancellationToken ct) => await db.PaymentChannels.OrderBy(c => c.Code).ToArrayAsync(ct);
    public Task<T> InGlobalTransactionAsync<T>(Func<Task<T>> action, CancellationToken ct) => BillingTransactions.RunAsync(db, "billing-payment-channels", action, ct);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
