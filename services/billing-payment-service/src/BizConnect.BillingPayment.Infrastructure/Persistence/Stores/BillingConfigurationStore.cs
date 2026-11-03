using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence.Stores;
public sealed class BillingConfigurationStore(BillingPaymentDbContext db, IPaymentProviderSelection? selection = null) : IChargeRuleStore, ITenantPaymentConfigurationStore, IReceivingChannelStore
{
    public Task<T> InTenantTransactionAsync<T>(Guid tenant, Func<Task<T>> operation, CancellationToken ct) => BillingTransactions.RunAsync(db, BillingTransactions.TenantKey(tenant), operation, ct);
    public Task<ChargeRule?> RuleAsync(Guid id, Guid tenant, CancellationToken ct) => db.ChargeRules.SingleOrDefaultAsync(x => x.ChargeRuleId == id && x.TenantId == tenant, ct);
    public async Task<IReadOnlyList<ChargeRule>> RuleFamilyAsync(Guid tenant, ChargeType type, Guid source, CancellationToken ct) => await db.ChargeRules.AsNoTracking().Where(x => x.TenantId == tenant && x.ChargeType == type && x.SourceRefId == source).ToArrayAsync(ct);
    public async Task<Page<ChargeRule>> RulesAsync(Guid tenant, ChargeType? type, Guid? source, ActiveStatus? status, DateTimeOffset? at, int page, int size, CancellationToken ct)
    {
        var query = db.ChargeRules.AsNoTracking().Where(x => x.TenantId == tenant);
        if (type is not null)
            query = query.Where(x => x.ChargeType == type);
        if (source is not null)
            query = query.Where(x => x.SourceRefId == source);
        if (status is not null)
            query = query.Where(x => x.Status == status);
        if (at is not null)
            query = query.Where(x => x.EffectiveFrom <= at && (x.EffectiveTo == null || at < x.EffectiveTo));
        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.EffectiveFrom).ThenBy(x => x.ChargeRuleId).Skip((page - 1) * size).Take(size).ToArrayAsync(ct), page, size, total);
    }

    public Task<PaymentChannel?> CanonicalChannelAsync(CancellationToken ct) => BizConnect.BillingPayment.Infrastructure.External.PaymentChannels.CanonicalAsync(db, selection?.Canonical ?? PaymentProvider.PAYOS, ct);
    public async Task<IReadOnlyList<PaymentChannel>> ChannelsAsync(CancellationToken ct) => await db.PaymentChannels.AsNoTracking().OrderBy(x => x.Code).ToArrayAsync(ct);
    public Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct) => db.PaymentChannels.AsNoTracking().SingleOrDefaultAsync(x => x.PaymentChannelId == id, ct);
    public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, Guid tenant, CancellationToken ct) => db.TenantPaymentConfigurations.SingleOrDefaultAsync(x => x.TenantPaymentConfigurationId == id && x.TenantId == tenant, ct);
    public async Task<Page<TenantPaymentConfiguration>> ConfigurationsAsync(Guid tenant, ActiveStatus? status, int page, int size, CancellationToken ct)
    {
        var query = db.TenantPaymentConfigurations.AsNoTracking().Where(x => x.TenantId == tenant);
        if (status is not null)
            query = query.Where(x => x.Status == status);
        var total = await query.CountAsync(ct);
        return new(await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.TenantPaymentConfigurationId).Skip((page - 1) * size).Take(size).ToArrayAsync(ct), page, size, total);
    }

    public async Task<IReadOnlyList<TenantPaymentConfiguration>> DefaultsAsync(Guid tenant, CancellationToken ct) => await db.TenantPaymentConfigurations.Where(x => x.TenantId == tenant && x.Status == ActiveStatus.ACTIVE && x.IsDefault).ToArrayAsync(ct);
    public void AddRule(ChargeRule rule) => db.ChargeRules.Add(rule);
    public void AddConfiguration(TenantPaymentConfiguration c) => db.TenantPaymentConfigurations.Add(c);
    public async Task SaveAsync(CancellationToken ct) => await db.SaveChangesAsync(ct);
}
