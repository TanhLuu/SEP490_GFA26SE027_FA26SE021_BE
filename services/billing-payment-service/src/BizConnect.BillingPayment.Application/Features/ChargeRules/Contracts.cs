using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.ChargeRules;
public sealed class ChargeRuleCreate
{
    public Guid TenantId { get; init; }
    public ChargeType ChargeType { get; init; }
    public Guid SourceRefId { get; init; }
    public decimal Amount { get; init; }
    public BillingCycle BillingCycle { get; init; }
    public DateTimeOffset EffectiveFrom { get; init; }
    public DateTimeOffset? EffectiveTo { get; init; }
}

public sealed class ChargeRuleUpdate
{
    public decimal Amount { get; init; }
    public DateTimeOffset? EffectiveTo { get; init; }
}

public sealed record ChargeRuleView(Guid ChargeRuleId, Guid TenantId, ChargeType ChargeType, Guid SourceRefId, decimal Amount, BillingCycle BillingCycle, DateTimeOffset EffectiveFrom, DateTimeOffset? EffectiveTo, ActiveStatus Status, DateTimeOffset CreatedAt);
public interface IChargeRuleStore
{
    Task<T> InTenantTransactionAsync<T>(Guid tenantId, Func<Task<T>> operation, CancellationToken ct);
    Task<ChargeRule?> RuleAsync(Guid id, Guid tenantId, CancellationToken ct);
    Task<IReadOnlyList<ChargeRule>> RuleFamilyAsync(Guid tenantId, ChargeType type, Guid source, CancellationToken ct);
    Task<Page<ChargeRule>> RulesAsync(Guid tenantId, ChargeType? type, Guid? source, ActiveStatus? status, DateTimeOffset? effectiveAt, int page, int size, CancellationToken ct);
    void AddRule(ChargeRule rule);
    Task SaveAsync(CancellationToken ct);
}
