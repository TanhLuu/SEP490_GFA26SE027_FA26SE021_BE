using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace BizConnect.CommunityEvent.Application.CheckIn;

/// <summary>Signing key of the rotating event venue QR; null when venue check-in is not configured.</summary>
public interface IVenueCodeKey
{
    byte[]? Key { get; }
}

public sealed class UnavailableVenueCodeKey : IVenueCodeKey
{
    public byte[]? Key => null;
}

/// <summary>
/// Rotating event venue code shown by staff and scanned by the registered participant. Stateless:
/// <c>cevq1.{tenant}.{event}.{window}.{hmac}</c> where window = unix seconds / 30. A code is accepted in
/// its own window and the next one, so a screenshot stops working within a minute. The code only proves
/// presence at the venue; attendance still requires the caller's own CONFIRMED registration.
/// </summary>
public static class VenueCodes
{
    public const int WindowSeconds = 30;
    private const string Prefix = "cevq1.";
    private const int MaxLength = 160;

    public static long Window(DateTimeOffset at) => at.ToUnixTimeSeconds() / WindowSeconds;

    public static VenueCodeDto Issue(byte[] key, Guid tenant, Guid eventId, DateTimeOffset now)
    {
        var window = Window(now);
        var code = $"{Prefix}{tenant:N}.{eventId:N}.{window.ToString(CultureInfo.InvariantCulture)}.{Sign(key, tenant, eventId, window)}";
        var next = DateTimeOffset.FromUnixTimeSeconds((window + 1) * WindowSeconds);
        var refresh = (int)Math.Clamp(Math.Ceiling((next - now).TotalSeconds), 1, WindowSeconds);
        return new(code, next.AddSeconds(WindowSeconds), refresh);
    }

    /// <summary>Malformed input throws ArgumentException; a well-formed but foreign, forged or stale code returns false.</summary>
    public static bool Verify(byte[] key, string? code, Guid tenant, Guid eventId, DateTimeOffset now)
    {
        if (code is null || code.Length > MaxLength || !code.StartsWith(Prefix, StringComparison.Ordinal))
            throw new ArgumentException("Invalid check-in request.");
        var parts = code[Prefix.Length..].Split('.');
        if (parts.Length != 4 || !Guid.TryParseExact(parts[0], "N", out var codeTenant) || !Guid.TryParseExact(parts[1], "N", out var codeEvent) ||
            !long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var window) || parts[3].Length != 64)
            throw new ArgumentException("Invalid check-in request.");
        if (codeTenant != tenant || codeEvent != eventId) return false;
        var current = Window(now);
        if (window != current && window != current - 1) return false;
        byte[] presented;
        try { presented = Convert.FromHexString(parts[3]); }
        catch (FormatException) { throw new ArgumentException("Invalid check-in request."); }
        return CryptographicOperations.FixedTimeEquals(presented, Convert.FromHexString(Sign(key, tenant, eventId, window)));
    }

    private static string Sign(byte[] key, Guid tenant, Guid eventId, long window) =>
        Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(
            $"community-event-venue:{tenant:D}:{eventId:D}:{window.ToString(CultureInfo.InvariantCulture)}")));
}

public sealed record VenueCodeDto(string Code, DateTimeOffset ExpiresAt, int RefreshAfterSeconds)
{
    public override string ToString() => "VenueCodeDto { Code = [REDACTED] }";
}

public sealed record VenueCheckInRequest(string Code)
{
    public override string ToString() => "VenueCheckInRequest { Code = [REDACTED] }";
}
