using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Domain.Entities;

public sealed class PaymentChannel
{
    public Guid PaymentChannelId { get; set; }
    public string Code { get; set; } = string.Empty;
    public PaymentProvider ProviderCode { get; set; }
    public PaymentChannelType ChannelType { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public ActiveStatus Status { get; set; }
}