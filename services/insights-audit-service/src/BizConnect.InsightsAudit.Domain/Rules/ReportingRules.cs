namespace BizConnect.InsightsAudit.Domain.Rules;

public static class ReportingRules
{
    public static string? NormalizeIpAddress(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        Require(value.Length <= 45 && System.Net.IPAddress.TryParse(value, out _), "INVALID_EVIDENCE");
        var address = System.Net.IPAddress.Parse(value);
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
    }
    public static void Require(bool condition, string code = "INVALID_FILTER", InsightsFailureKind kind = InsightsFailureKind.Invalid)
    { if (!condition) throw new InsightsFailure(kind, code); }
    public static void Period(DateTimeOffset start, DateTimeOffset end)
    { Require(start.Offset == TimeSpan.Zero && end.Offset == TimeSpan.Zero && start < end && end - start <= TimeSpan.FromDays(366)); }
    public static void Page(int page, int size) => Require(page is >= 1 and <= 10000 && size is >= 1 and <= 100);
    public static Guid StableId(string value) => new(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)).AsSpan(0, 16));
}
