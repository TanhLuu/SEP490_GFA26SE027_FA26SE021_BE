using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BizConnect.BillingPayment.Infrastructure.Payments;

/// <summary>`Payments:Provider` (PAYOS, the default) supplies the fallback when SA has not selected an active channel.</summary>
public sealed class ConfiguredPaymentProviderSelection(IConfiguration configuration) : IPaymentProviderSelection
{
    public PaymentProvider Canonical { get; } = Parse(configuration["Payments:Provider"]);

    private static PaymentProvider Parse(string? value) =>
        string.IsNullOrWhiteSpace(value) ? PaymentProvider.PAYOS
        : Enum.TryParse<PaymentProvider>(value, ignoreCase: false, out var provider) && Enum.IsDefined(provider) ? provider
        : throw new BillingException(503, "PAYMENT_PROVIDER_CONFIGURATION_INVALID");
}

public static class PaymentChannels
{
    /// <summary>The channel row of a provider: code equals the provider code (PAYOS).</summary>
    public static async Task<PaymentChannel?> CanonicalAsync(BillingPaymentDbContext db, PaymentProvider provider, CancellationToken ct)
    {
        var active = await db.PaymentChannels.AsNoTracking().Where(x => x.Status == ActiveStatus.ACTIVE
            && x.ChannelType == PaymentChannelType.ONLINE_GATEWAY
            && x.ProviderCode == PaymentProvider.PAYOS && x.Code == "PAYOS")
            .Take(2).ToArrayAsync(ct);
        if (active.Length > 1) throw new BillingException(409, "PAYMENT_CHANNEL_SELECTION_AMBIGUOUS");
        if (active.Length == 1) return active[0];
        // Configuration is a compatibility fallback when no operator-selected channel is active.
        var code = provider.ToString();
        return await db.PaymentChannels.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Code == code && x.ProviderCode == provider && x.ChannelType == PaymentChannelType.ONLINE_GATEWAY, ct);
    }
}
