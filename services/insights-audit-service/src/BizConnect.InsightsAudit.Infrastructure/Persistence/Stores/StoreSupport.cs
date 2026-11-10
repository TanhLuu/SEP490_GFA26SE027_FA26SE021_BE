using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.InsightsAudit.Application.Common;
using BizConnect.InsightsAudit.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.InsightsAudit.Infrastructure.Persistence.Stores;

internal static class StoreSupport
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    internal static DateTimeOffset Micro(DateTimeOffset value) => new(value.UtcTicks / 10 * 10, TimeSpan.Zero);
    internal static long LockId(string value) => BitConverter.ToInt64(SHA256.HashData(Encoding.UTF8.GetBytes(value)), 0);
    internal static Task LockAsync(InsightsAuditDbContext db, string value, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({LockId(value)})", ct);
    internal static string? OriginIp(ICurrentActor? currentActor, Guid actor) => currentActor?.AccountId == actor
        ? ReportingRules.NormalizeIpAddress(currentActor.IpAddress) : null;
}
