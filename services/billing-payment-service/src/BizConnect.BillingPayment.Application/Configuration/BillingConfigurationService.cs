using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Configuration.BillingActor;

namespace BizConnect.BillingPayment.Application.Configuration;

public sealed class BillingConfigurationService(IBillingConfigurationStore store, IBillingActor actor, TimeProvider clock)
{
    private static void PageAndStatus(int page, int size, ActiveStatus? status)
    {
        Require(page > 0 && page <= 100000 && size is > 0 and <= 100, 400, "INVALID_PAGINATION");
        Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
    }
    private static void Price(decimal amount, string currency)
    { Require(ConfigurationRules.Amount(amount), 400, "INVALID_AMOUNT"); Require(ConfigurationRules.Currency(currency), 400, "INVALID_CURRENCY"); }
    private static ChargeRuleView View(ChargeRule r) => new(r.ChargeRuleId,r.TenantId,r.ChargeType,r.SourceRefId,r.Amount,r.Currency,r.BillingCycle,r.EffectiveFrom,r.EffectiveTo,r.Status,r.CreatedAt);
    private static TenantConfigurationView View(TenantPaymentConfiguration c) => new(c.TenantPaymentConfigurationId,c.TenantId,c.PaymentChannelId,c.DestinationType,
        c.DestinationReference,c.SecretReference is not null,c.VerificationMethod,c.IsDefault,c.Status,c.CreatedAt,c.UpdatedAt);
    private async Task<ChargeRule> Rule(Guid tenant, Guid id, CancellationToken ct) =>
        await store.RuleAsync(id,tenant,ct) ?? throw new BillingException(404,"CHARGE_RULE_NOT_FOUND");
    private async Task<TenantPaymentConfiguration> Configuration(Guid tenant, Guid id, CancellationToken ct) =>
        await store.ConfigurationAsync(id,tenant,ct) ?? throw new BillingException(404,"TENANT_CONFIGURATION_NOT_FOUND");
    private async Task NoOverlap(ChargeRule rule, CancellationToken ct)
    {
        if (rule.Status != ActiveStatus.ACTIVE) return;
        var family = await store.RuleFamilyAsync(rule.TenantId,rule.ChargeType,rule.SourceRefId,ct);
        Require(!family.Any(other => other.ChargeRuleId != rule.ChargeRuleId && other.Status == ActiveStatus.ACTIVE &&
            ConfigurationRules.Overlaps(rule.EffectiveFrom,rule.EffectiveTo,other.EffectiveFrom,other.EffectiveTo)),409,"ACTIVE_CHARGE_PERIOD_OVERLAP");
    }
    public Task<ChargeRuleView> CreateRuleAsync(ChargeRuleCreate input, CancellationToken ct)
    {
        actor.Association(input.TenantId);
        Require(input.SourceRefId != Guid.Empty && Enum.IsDefined(input.ChargeType) && Enum.IsDefined(input.BillingCycle),400,"INVALID_CHARGE_RULE");
        Price(input.Amount,input.Currency); Require(ConfigurationRules.Period(input.EffectiveFrom,input.EffectiveTo),400,"INVALID_EFFECTIVE_PERIOD");
        return store.InTenantTransactionAsync(input.TenantId,async () =>
        {
            var rule = new ChargeRule { ChargeRuleId=Guid.NewGuid(),TenantId=input.TenantId,ChargeType=input.ChargeType,SourceRefId=input.SourceRefId,
                Amount=input.Amount,Currency=input.Currency,BillingCycle=input.BillingCycle,EffectiveFrom=input.EffectiveFrom.ToUniversalTime(),
                EffectiveTo=input.EffectiveTo?.ToUniversalTime(),Status=ActiveStatus.ACTIVE,CreatedAt=clock.GetUtcNow() };
            await NoOverlap(rule,ct); store.AddRule(rule); await store.SaveAsync(ct); return View(rule);
        },ct);
    }
    public async Task<ChargeRuleView> GetRuleAsync(Guid tenantId, Guid id, CancellationToken ct)
    { actor.Association(tenantId); return View(await Rule(tenantId,id,ct)); }
    public async Task<Page<ChargeRuleView>> RulesAsync(Guid tenantId, ChargeType? type, Guid? source, ActiveStatus? status, DateTimeOffset? effectiveAt, int page, int size, CancellationToken ct)
    {
        actor.Association(tenantId); PageAndStatus(page,size,status);
        Require(type is null || Enum.IsDefined(type.Value),400,"INVALID_CHARGE_TYPE"); Require(source is null || source != Guid.Empty,400,"INVALID_SOURCE_REFERENCE");
        var result = await store.RulesAsync(tenantId,type,source,status,effectiveAt?.ToUniversalTime(),page,size,ct);
        return new(result.Items.Select(View).ToArray(),result.PageNumber,result.PageSize,result.Total);
    }
    public Task<ChargeRuleView> UpdateRuleAsync(Guid tenantId, Guid id, ChargeRuleUpdate input, CancellationToken ct)
    {
        actor.Association(tenantId); Price(input.Amount,input.Currency);
        return store.InTenantTransactionAsync(tenantId,async () =>
        {
            var rule=await Rule(tenantId,id,ct); var now=clock.GetUtcNow();
            Require(rule.EffectiveTo is null || rule.EffectiveTo > now,409,"HISTORICAL_RULE_IMMUTABLE");
            Require(rule.EffectiveFrom > now || rule.Amount == input.Amount && rule.Currency == input.Currency,409,"HISTORICAL_PRICE_IMMUTABLE");
            Require(ConfigurationRules.Period(rule.EffectiveFrom,input.EffectiveTo) && (input.EffectiveTo is null || input.EffectiveTo > now),400,"INVALID_EFFECTIVE_PERIOD");
            rule.Amount=input.Amount; rule.Currency=input.Currency; rule.EffectiveTo=input.EffectiveTo?.ToUniversalTime();
            await NoOverlap(rule,ct); await store.SaveAsync(ct); return View(rule);
        },ct);
    }
    public Task<ChargeRuleView> RuleStatusAsync(Guid tenantId, Guid id, bool active, CancellationToken ct)
    {
        actor.Association(tenantId);
        return store.InTenantTransactionAsync(tenantId,async () =>
        {
            var rule=await Rule(tenantId,id,ct);
            if (active) Require(rule.EffectiveTo is null || rule.EffectiveTo > clock.GetUtcNow(),409,"HISTORICAL_RULE_IMMUTABLE");
            rule.Status=active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE;
            await NoOverlap(rule,ct); await store.SaveAsync(ct); return View(rule);
        },ct);
    }
    public async Task<PaymentChannelView> ChannelAsync(CancellationToken ct)
    {
        actor.ChannelReader(); var channel=await store.MoMoChannelAsync(ct) ?? throw new BillingException(404,"MOMO_CHANNEL_NOT_CONFIGURED");
        return new(channel.PaymentChannelId,channel.Code,channel.ProviderCode,channel.ChannelType,channel.DisplayName,channel.Status);
    }
    private async Task<PaymentChannel> ActiveChannel(CancellationToken ct)
    {
        var channel=await store.MoMoChannelAsync(ct) ?? throw new BillingException(409,"MOMO_CHANNEL_NOT_CONFIGURED");
        Require(channel.Status==ActiveStatus.ACTIVE,409,"MOMO_CHANNEL_INACTIVE"); return channel;
    }
    private static void Metadata(string destination, string? reference, VerificationMethod method)
    {
        Require(ConfigurationRules.Destination(destination),400,"INVALID_DESTINATION_REFERENCE");
        Require(reference is null || ConfigurationRules.SecretReference(reference),400,"INVALID_SECRET_REFERENCE");
        Require(ConfigurationRules.Verification(method),400,"INVALID_VERIFICATION_METHOD");
    }
    public Task<TenantConfigurationView> CreateConfigurationAsync(TenantConfigurationCreate input, CancellationToken ct)
    {
        actor.Association(input.TenantId); Require(input.DestinationType==DestinationType.MERCHANT_ACCOUNT,400,"INVALID_DESTINATION_TYPE");
        Metadata(input.DestinationReference,input.SecretReference,input.VerificationMethod);
        return store.InTenantTransactionAsync(input.TenantId,async () =>
        {
            var channel=await ActiveChannel(ct); Require(input.PaymentChannelId==channel.PaymentChannelId,400,"NON_CANONICAL_PAYMENT_CHANNEL");
            var now=clock.GetUtcNow();
            var c=new TenantPaymentConfiguration { TenantPaymentConfigurationId=Guid.NewGuid(),TenantId=input.TenantId,PaymentChannelId=channel.PaymentChannelId,
                DestinationType=DestinationType.MERCHANT_ACCOUNT,DestinationReference=input.DestinationReference,SecretReference=input.SecretReference,
                VerificationMethod=input.VerificationMethod,IsDefault=false,Status=ActiveStatus.INACTIVE,CreatedAt=now,UpdatedAt=now };
            store.AddConfiguration(c); await store.SaveAsync(ct); return View(c);
        },ct);
    }
    public async Task<TenantConfigurationView> GetConfigurationAsync(Guid tenantId, Guid id, CancellationToken ct)
    { actor.Association(tenantId); return View(await Configuration(tenantId,id,ct)); }
    public async Task<Page<TenantConfigurationView>> ConfigurationsAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct)
    {
        actor.Association(tenantId); PageAndStatus(page,size,status);
        var result=await store.ConfigurationsAsync(tenantId,status,page,size,ct);
        return new(result.Items.Select(View).ToArray(),result.PageNumber,result.PageSize,result.Total);
    }
    public Task<TenantConfigurationView> UpdateConfigurationAsync(Guid tenantId, Guid id, TenantConfigurationUpdate input, CancellationToken ct)
    {
        actor.Association(tenantId); Metadata(input.DestinationReference,input.SecretReference,input.VerificationMethod);
        Require(!input.ClearSecretReference || input.SecretReference is null,400,"CONFLICTING_SECRET_REFERENCE");
        return store.InTenantTransactionAsync(tenantId,async () =>
        {
            var c=await Configuration(tenantId,id,ct); c.DestinationReference=input.DestinationReference;c.VerificationMethod=input.VerificationMethod;
            if(input.ClearSecretReference) c.SecretReference=null; else if(input.SecretReference is not null)c.SecretReference=input.SecretReference;
            c.UpdatedAt=clock.GetUtcNow(); await store.SaveAsync(ct);return View(c);
        },ct);
    }
    public Task<TenantConfigurationView> ConfigurationStatusAsync(Guid tenantId, Guid id, bool active, CancellationToken ct)
    {
        actor.Association(tenantId);
        return store.InTenantTransactionAsync(tenantId,async () =>
        {
            var c=await Configuration(tenantId,id,ct);
            if(active){var channel=await ActiveChannel(ct); Require(c.PaymentChannelId==channel.PaymentChannelId,409,"NON_CANONICAL_PAYMENT_CHANNEL");}
            c.Status=active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE; if(!active)c.IsDefault=false;
            c.UpdatedAt=clock.GetUtcNow();await store.SaveAsync(ct);return View(c);
        },ct);
    }
    public Task<TenantConfigurationView> DefaultAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        actor.Association(tenantId);
        return store.InTenantTransactionAsync(tenantId,async () =>
        {
            var c=await Configuration(tenantId,id,ct);var channel=await ActiveChannel(ct);
            Require(c.Status==ActiveStatus.ACTIVE && c.PaymentChannelId==channel.PaymentChannelId,409,"DEFAULT_CONFIGURATION_NOT_ACTIVE");
            foreach(var previous in await store.DefaultsAsync(tenantId,channel.PaymentChannelId,ct))
            { previous.IsDefault=false;previous.UpdatedAt=clock.GetUtcNow(); }
            // Flush old defaults before setting the new one: PostgreSQL partial uniqueness is immediate.
            // Both saves commit atomically; failure restores the previous default.
            await store.SaveAsync(ct);
            c.IsDefault=true;c.UpdatedAt=clock.GetUtcNow();await store.SaveAsync(ct);return View(c);
        },ct);
    }
}