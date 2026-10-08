namespace BizConnect.InsightsAudit.Domain;
public sealed class InsightsFailure(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
public static class ReportingRules
{
    public static void Require(bool condition, string code = "INVALID_FILTER", int status = 400)
    { if (!condition) throw new InsightsFailure(status, code); }
    public static void Period(DateTimeOffset start, DateTimeOffset end)
    { Require(start.Offset == TimeSpan.Zero && end.Offset == TimeSpan.Zero && start < end && end - start <= TimeSpan.FromDays(366)); }
    public static void Page(int page, int size) => Require(page is >= 1 and <= 10000 && size is >= 1 and <= 100);
    public static Guid StableId(string value) => new(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)).AsSpan(0, 16));
}
