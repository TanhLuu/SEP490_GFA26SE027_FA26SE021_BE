using System.Text.RegularExpressions;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Entities;

namespace BizConnect.BillingPayment.Domain.Policies;

public static partial class ConfigurationRules
{
    public static bool SupportedChannel(PaymentChannel channel) => Enum.IsDefined(channel.ProviderCode)
        && channel.Code == channel.ProviderCode.ToString() && channel.ChannelType == PaymentChannelType.ONLINE_GATEWAY;
    public static bool Overlaps(DateTimeOffset from, DateTimeOffset? to, DateTimeOffset otherFrom, DateTimeOffset? otherTo) =>
        (otherTo is null || from < otherTo) && (to is null || otherFrom < to);

    public static bool Amount(decimal amount) => amount > 0 && amount <= 9999999999999999.99m && decimal.Round(amount, 2) == amount;
    public static bool PayableAmount(decimal amount) => amount is >= 1000 and <= 50000000 && amount == decimal.Truncate(amount);
    public static bool Period(DateTimeOffset from, DateTimeOffset? to) => from != default && (to is null || to > from);
    public static bool Destination(string? value) => value is not null && DestinationPattern().IsMatch(value)
        && !value.Contains("password", StringComparison.OrdinalIgnoreCase)
        && !value.Contains("secretkey", StringComparison.OrdinalIgnoreCase)
        && !value.Contains("accesskey", StringComparison.OrdinalIgnoreCase);
    public static bool SecretReference(string? value) => value is { Length: > 0 and <= 500 }
        && Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "secret" or "vault" or "env"
        && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;
    public static bool Verification(VerificationMethod method) => Enum.IsDefined(method);
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._:-]{0,499}\\z", RegexOptions.CultureInvariant)] private static partial Regex DestinationPattern();
}
