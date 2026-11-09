using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class PayoutAccountStore(BillingPaymentDbContext db) : IPayoutAccountStore
{
    public Task<T> InScopeTransactionAsync<T>(Guid? tenant, Func<Task<T>> action, CancellationToken ct) => BillingTransactions.RunAsync(db, tenant is { } id ? BillingTransactions.TenantKey(id) : "billing-platform-merchant", action, ct);
    public Task<PayoutAccount?> LatestAsync(Guid? tenant, CancellationToken ct) => db.PayoutAccounts.Where(x => x.TenantId == tenant).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.PayoutAccountId).FirstOrDefaultAsync(ct);
    public Task<PayoutAccount?> ActiveAsync(Guid? tenant, CancellationToken ct) => db.PayoutAccounts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Status == ActiveStatus.ACTIVE, ct);
    public Task<PayoutAccount?> FindAsync(Guid id, CancellationToken ct) => db.PayoutAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.PayoutAccountId == id, ct);
    public void Add(PayoutAccount account) => db.PayoutAccounts.Add(account);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
