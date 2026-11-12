using System.Security.Cryptography;
using System.Text;

namespace BizConnect.BillingPayment.Application.Features.Insights;
public static class InsightsRules
{
    public const string Producer = "billing-payment-service";
    /// <summary>A stable source id for one fact of an owner row (e.g. a receiving account's submission or its decision).</summary>
    public static Guid Part(Guid source, string part) => new(SHA256.HashData(Encoding.UTF8.GetBytes($"{source:D}:{part}")).AsSpan(0, 16));
    public static Guid EvidenceId(string channel, Guid source, Guid? tenant) => new(SHA256.HashData(Encoding.UTF8.GetBytes($"{Producer}:{channel}:{source:D}:{tenant}")).AsSpan(0, 16));
    public static InsightEvidence Evidence(string channel, Guid source, Guid? tenant, string category, string action, string resource, Guid resourceId, DateTimeOffset at, Guid? actor = null) => new(EvidenceId(channel, source, tenant), Producer, $"{Producer}.{channel}.v1", 1, tenant, category, action, resource, resourceId, "SUCCESS", actor, null, at);
    // Cursor is the ORIGINAL owner UUID, never a timestamp/lookback. A full bounded
    // scan is replayed each operator cycle; late commits are picked up next cycle.
    public static InsightEvidencePage Page(IReadOnlyList<(Guid Source, InsightEvidence Value)> rows, int size) => new(rows.Take(size).Select(x => x.Value).ToArray(), rows.Count > size ? rows[size - 1].Source : null);
}
