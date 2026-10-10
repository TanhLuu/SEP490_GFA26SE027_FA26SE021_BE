using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class ChargeRule
{
    public Guid ChargeRuleId { get; set; }
    public Guid TenantId { get; set; }
    public ChargeType ChargeType { get; set; }
    public Guid SourceRefId { get; set; }
    public decimal Amount { get; set; }
    public BillingCycle BillingCycle { get; set; }
    public DateTimeOffset EffectiveFrom { get; set; }
    public DateTimeOffset? EffectiveTo { get; set; }
    public ActiveStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}