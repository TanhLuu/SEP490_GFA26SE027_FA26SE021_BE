using BizConnect.BillingPayment.Application.Features.TenantLifecycle;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class TenantLifecycleStore(BillingPaymentDbContext db) : ITenantLifecycleStore
{
    public Task<int> PendingInvoicesAsync(Guid tenant, CancellationToken ct) =>
        db.Invoices.AsNoTracking().CountAsync(i => i.TenantId == tenant && i.Status == InvoiceStatus.ISSUED, ct);
}
