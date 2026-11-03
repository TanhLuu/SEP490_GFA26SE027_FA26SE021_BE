using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Features.PaymentChannels;
public sealed record PaymentChannelView(Guid PaymentChannelId, string Code, PaymentProvider ProviderCode, PaymentChannelType ChannelType, string DisplayName, ActiveStatus Status);
public interface IReceivingChannelStore
{
    /// <summary>The channel selected by SA; configuration supplies the fallback when none is active.</summary>
    Task<PaymentChannel?> CanonicalChannelAsync(CancellationToken ct);
    Task<IReadOnlyList<PaymentChannel>> ChannelsAsync(CancellationToken ct);
    Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct);
}
