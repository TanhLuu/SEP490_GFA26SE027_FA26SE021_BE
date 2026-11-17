using BizConnect.BillingPayment.Application.Features.PayoutAccounts;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.Tenancy;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class PayoutAccountStore(BillingPaymentDbContext db) : IPayoutAccountStore
{
    public Task<T> InScopeTransactionAsync<T>(Guid? tenant, Func<Task<T>> action, CancellationToken ct) => BillingTransactions.RunAsync(db, tenant is { } id ? BillingTransactions.TenantKey(id) : "billing-platform-merchant", action, ct);
    public Task<PayoutAccount?> LatestAsync(Guid? tenant, CancellationToken ct) => db.PayoutAccounts.Where(x => x.TenantId == tenant).OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.PayoutAccountId).FirstOrDefaultAsync(ct);
    public Task<PayoutAccount?> ActiveAsync(Guid? tenant, CancellationToken ct) => tenant is null
        ? PlatformAsync(() => db.PayoutAccounts.SingleOrDefaultAsync(x => x.TenantId == null && x.Status == ActiveStatus.ACTIVE, ct))
        : db.PayoutAccounts.SingleOrDefaultAsync(x => x.TenantId == tenant && x.Status == ActiveStatus.ACTIVE, ct);
    public async Task<PayoutAccount?> FindAsync(Guid id, CancellationToken ct) =>
        await db.PayoutAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.PayoutAccountId == id, ct)
        ?? (TenantData.Current.System ? null
            : await PlatformAsync(() => db.PayoutAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.PayoutAccountId == id && x.TenantId == null, ct)));
    public Task<PayoutAccount?> TrackedAsync(Guid id, CancellationToken ct) => db.PayoutAccounts.SingleOrDefaultAsync(x => x.PayoutAccountId == id, ct);
    public async Task<IReadOnlyList<PayoutAccount>> ListAsync(Guid? tenant, PayoutReviewStatus? status, int limit, CancellationToken ct, bool everyTenant = false)
    {
        var rows = db.PayoutAccounts.AsNoTracking().Where(x => everyTenant ? x.TenantId != null : x.TenantId == tenant);
        if (status is { } review)
            rows = rows.Where(x => x.ReviewStatus == review);
        return await rows.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.PayoutAccountId).Take(limit).ToArrayAsync(ct);
    }
    public void Add(PayoutAccount account) => db.PayoutAccounts.Add(account);
    public void AddEvent(OutboxMessage message) => db.OutboxMessages.Add(message);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);

    /// <summary>Row-level security hides the platform's own accounts (no association) inside an association's scope.
    /// Paying a BizConnect plan runs in that scope but must use the platform account, so only reads of platform rows
    /// switch to the system scope; other associations' accounts stay hidden.</summary>
    internal static async Task<T> PlatformAsync<T>(Func<Task<T>> read)
    {
        using var scope = TenantData.ForSystem();
        return await read();
    }
}
