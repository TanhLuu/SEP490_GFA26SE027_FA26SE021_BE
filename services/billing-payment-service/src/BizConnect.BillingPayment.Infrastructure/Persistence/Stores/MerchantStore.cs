using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class MerchantStore(BillingPaymentDbContext db) : IMerchantStore, IMerchantReceivingStore
{
    public Task<T> InScopeTransactionAsync<T>(Guid scopeId, Func<Task<T>> action, CancellationToken ct) => BillingTransactions.RunAsync(db, scopeId == Guid.Empty ? "billing-platform-merchant" : BillingTransactions.TenantKey(scopeId), action, ct);
    public Task<PaymentChannel?> ChannelAsync(Guid id, CancellationToken ct) => db.PaymentChannels.SingleOrDefaultAsync(x => x.PaymentChannelId == id, ct);
    public Task<MerchantCredential?> CurrentAsync(string scopeType, Guid scopeId, Guid channelId, CancellationToken ct) => db.MerchantCredentials.SingleOrDefaultAsync(x => x.ScopeType == scopeType && x.ScopeId == scopeId && x.PaymentChannelId == channelId && x.IsCurrent, ct);
    public Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct) => db.MerchantCredentials.AsNoTracking().SingleOrDefaultAsync(x => x.ScopeType == "PLATFORM" && x.ScopeId == Guid.Empty && x.ProviderCode == provider && x.IsCurrent, ct);
    public Task<bool> SharedAsync(PaymentProvider provider, string merchant, string scopeType, Guid scopeId, CancellationToken ct) => db.MerchantCredentials.AsNoTracking().AnyAsync(c => c.ProviderCode == provider && c.MerchantId == merchant && c.IsCurrent && (c.ScopeType != scopeType || c.ScopeId != scopeId), ct);
    public Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct) => db.MerchantCredentials.AsNoTracking().SingleOrDefaultAsync(x => x.MerchantCredentialId == id, ct);
    public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, Guid tenant, CancellationToken ct) => db.TenantPaymentConfigurations.SingleOrDefaultAsync(x => x.TenantPaymentConfigurationId == id && x.TenantId == tenant, ct);
    public Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct) => db.TenantPaymentConfigurations.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenant && x.IsDefault && x.Status == ActiveStatus.ACTIVE, ct);
    public void Add(MerchantCredential c) => db.MerchantCredentials.Add(c);
    public void Add(TenantPaymentConfiguration c) => db.TenantPaymentConfigurations.Add(c);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
