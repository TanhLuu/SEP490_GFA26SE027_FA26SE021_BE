using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class ReconciliationItem
{
    public Guid ReconciliationItemId { get; set; }
    public Guid ReconciliationBatchId { get; set; }
    public Guid? PaymentTransactionId { get; set; }
    public string ProviderTransactionId { get; set; } = string.Empty;
    public decimal ProviderAmount { get; set; }
    public decimal? SystemAmount { get; set; }
    public MatchStatus MatchStatus { get; set; }
    public string? Note { get; set; }
}