using System.Globalization;
using System.Security.Claims;
using BizConnect.Contracts.Insights.V1;
using Grpc.Core;

namespace BizConnect.Insights;

/// <summary>How a request id (tenant id or pagination cursor) is parsed. <see cref="Lenient"/> mirrors the original
/// <see cref="Guid.Parse(string)"/> copies: a malformed value throws <see cref="FormatException"/>, which the gRPC fault
/// interceptor reports as InvalidArgument INVALID_REQUEST. <see cref="StrictD"/> is IAM's stricter rule: exactly the
/// "D" format and never empty, otherwise InvalidArgument INVALID_REQUEST is thrown directly.</summary>
public enum InsightIdParsing
{
    Lenient,
    StrictD
}

/// <summary>Which tenant scopes an evidence channel accepts for the calling token.</summary>
public enum InsightEvidenceScopeRule
{
    /// <summary>Any scope bound in the token: one association or PLATFORM (IAM, platform-tenant).</summary>
    PlatformAllowed,
    /// <summary>One association only; a PLATFORM-scoped token is rejected (billing-payment, community-event).</summary>
    TenantRequired,
    /// <summary>One association for every channel; a PLATFORM-scoped token may read only "admin-history"
    /// (b2b-networking, company-membership).</summary>
    PlatformOnlyForAdminHistory
}

/// <summary>Shared request validation for the Insights read endpoints (gRPC sync services and internal HTTP readers).
/// Only rules that were already identical across the service copies live here; per-service differences (tenant scope
/// rule, id strictness, channel whitelist) are explicit options passed by each service. Data access and evidence
/// construction stay in the owning service.</summary>
public static class InsightEvidenceRequests
{
    public const string ScopeClaim = "insights.read.tenant";
    public const string PlatformScope = "PLATFORM";
    public const int DefaultPageSize = 100;
    public const int MinimumPageSize = 1;
    public const int MaximumPageSize = 100;

    private const string ForbiddenScopeCode = "FORBIDDEN_SCOPE";
    private const string InvalidRequestCode = "INVALID_REQUEST";
    private const string InvalidChannelOrSizeCode = "INVALID_CHANNEL_OR_SIZE";
    private const string InvalidPeriodCode = "INVALID_PERIOD";
    private const string InvalidPeriodAlignmentCode = "INVALID_PERIOD_ALIGNMENT";

    /// <summary>True when the signed <see cref="ScopeClaim"/> equals the canonical "D" form of <paramref name="tenantId"/>,
    /// or "PLATFORM" when no tenant is requested.</summary>
    public static bool MatchesScope(ClaimsPrincipal user, Guid? tenantId)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.FindFirst(ScopeClaim)?.Value == (tenantId?.ToString("D") ?? PlatformScope);
    }

    public static bool MatchesScope(ServerCallContext context, Guid? tenantId)
    {
        ArgumentNullException.ThrowIfNull(context);
        return MatchesScope(context.GetHttpContext().User, tenantId);
    }

    /// <summary>Blank or "PLATFORM" means the platform scope (null); any other value is parsed with the service's rule.</summary>
    public static Guid? ParseTenantId(string? value, InsightIdParsing parsing)
    {
        if (string.IsNullOrWhiteSpace(value) || value == PlatformScope)
            return null;
        return ParseId(value, parsing);
    }

    /// <summary>Blank means the first page (null cursor); any other value is parsed with the service's rule.</summary>
    public static Guid? ParseCursor(string? value, InsightIdParsing parsing)
        => string.IsNullOrWhiteSpace(value) ? null : ParseId(value, parsing);

    private static Guid ParseId(string value, InsightIdParsing parsing) => parsing switch
    {
        InsightIdParsing.Lenient => Guid.Parse(value),
        InsightIdParsing.StrictD => Guid.TryParseExact(value, "D", out var id) && id != Guid.Empty
            ? id
            : throw InvalidRequest(),
        _ => throw new ArgumentOutOfRangeException(nameof(parsing), parsing, null)
    };

    /// <summary>Daily snapshots are scoped to one association only; a PLATFORM token or empty tenant is forbidden.</summary>
    public static void RequireSnapshotScope(ClaimsPrincipal user, Guid? tenantId)
    {
        if (!MatchesScope(user, tenantId) || tenantId is null || tenantId == Guid.Empty)
            throw ForbiddenScope();
    }

    public static void RequireSnapshotScope(ServerCallContext context, Guid? tenantId)
    {
        ArgumentNullException.ThrowIfNull(context);
        RequireSnapshotScope(context.GetHttpContext().User, tenantId);
    }

    /// <summary>Checks the signed scope binding for an evidence page according to the service's rule, in the same order as
    /// the original copies (claim match first, then the tenant requirement, then the platform/channel exception).</summary>
    public static void RequireEvidenceScope(ClaimsPrincipal user, Guid? tenantId, string channel, InsightEvidenceScopeRule rule)
    {
        var allowed = rule switch
        {
            InsightEvidenceScopeRule.PlatformAllowed => MatchesScope(user, tenantId),
            InsightEvidenceScopeRule.TenantRequired => MatchesScope(user, tenantId) && tenantId is not null && tenantId != Guid.Empty,
            InsightEvidenceScopeRule.PlatformOnlyForAdminHistory => MatchesScope(user, tenantId) && tenantId != Guid.Empty
                && (tenantId is not null || channel == "admin-history"),
            _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, null)
        };
        if (!allowed)
            throw ForbiddenScope();
    }

    public static void RequireEvidenceScope(ServerCallContext context, Guid? tenantId, string channel, InsightEvidenceScopeRule rule)
    {
        ArgumentNullException.ThrowIfNull(context);
        RequireEvidenceScope(context.GetHttpContext().User, tenantId, channel, rule);
    }

    /// <summary>Resolves the requested page size (100 when not sent) and checks the 1..100 limit and the service's
    /// ordinal channel whitelist.</summary>
    public static int ValidateEvidencePage(bool hasSize, int size, string channel, IReadOnlyCollection<string> allowedChannels)
    {
        var resolved = hasSize ? size : DefaultPageSize;
        if (resolved is < MinimumPageSize or > MaximumPageSize || !IsAllowedChannel(channel, allowedChannels))
            throw new RpcException(new Status(StatusCode.InvalidArgument, InvalidChannelOrSizeCode));
        return resolved;
    }

    public static bool IsAllowedChannel(string? channel, IReadOnlyCollection<string> allowedChannels)
        => channel is not null && allowedChannels.Contains(channel, StringComparer.Ordinal);

    /// <summary>Parses one daily snapshot window: both instants round-trip, UTC, start is a Vietnam business-day start,
    /// end is exactly one day later and start is not in the future.</summary>
    public static (DateTimeOffset Start, DateTimeOffset End) ValidateDailySnapshotPeriod(string startText, string endText, DateTimeOffset? now = null)
    {
        if (!DateTimeOffset.TryParse(startText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var start) ||
            !DateTimeOffset.TryParse(endText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var end))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, InvalidPeriodCode));
        }

        if (start.Offset != TimeSpan.Zero || end.Offset != TimeSpan.Zero ||
            !BizConnect.Time.VietnamTime.IsDayStart(start) || end - start != TimeSpan.FromDays(1) ||
            start > (now ?? DateTimeOffset.UtcNow))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, InvalidPeriodAlignmentCode));
        }

        return (start, end);
    }

    /// <summary>HTTP engagement-signals window: non-empty association/company, UTC, positive span up to 366 days,
    /// ending no later than one minute from now.</summary>
    public static bool IsValidSignalWindow(Guid tenantId, Guid companyId, DateTimeOffset start, DateTimeOffset end, DateTimeOffset? now = null)
        => tenantId != Guid.Empty && companyId != Guid.Empty && start.Offset == TimeSpan.Zero && end.Offset == TimeSpan.Zero
            && start < end && end - start <= TimeSpan.FromDays(366) && end <= (now ?? DateTimeOffset.UtcNow).AddMinutes(1);

    private static RpcException ForbiddenScope() => new(new Status(StatusCode.PermissionDenied, ForbiddenScopeCode));
    private static RpcException InvalidRequest() => new(new Status(StatusCode.InvalidArgument, InvalidRequestCode));
}

/// <summary>Maps owner-service items to their proto messages. The wire values are unchanged: ids in "D" format, instants
/// in "O" format, decimals in the invariant culture, absent values as empty strings.</summary>
public static class InsightProto
{
    public static OwnerMetricItem ToMetricItem(string producer, string code, Guid? tenantId, string dimensionType, Guid? dimensionId,
        string? dimensionLabel, decimal value, DateTimeOffset periodStart, DateTimeOffset periodEnd, DateTimeOffset capturedAt) => new()
    {
        Producer = producer,
        Code = code,
        TenantId = tenantId?.ToString("D") ?? string.Empty,
        DimensionType = dimensionType,
        DimensionId = dimensionId?.ToString("D") ?? string.Empty,
        DimensionLabel = dimensionLabel ?? string.Empty,
        Value = value.ToString(CultureInfo.InvariantCulture),
        PeriodStart = periodStart.ToString("O"),
        PeriodEnd = periodEnd.ToString("O"),
        CapturedAt = capturedAt.ToString("O")
    };

    public static OwnerEvidenceItem ToEvidenceItem(Guid eventId, string producer, string eventType, int payloadVersion, Guid? tenantId,
        string category, string action, string resourceType, Guid? resourceId, string result, Guid? actorId, Guid? correlationId,
        DateTimeOffset occurredAt, string? ipAddress = null) => new()
    {
        EventId = eventId.ToString("D"),
        Producer = producer,
        EventType = eventType,
        PayloadVersion = payloadVersion,
        TenantId = tenantId?.ToString("D") ?? string.Empty,
        Category = category,
        Action = action,
        ResourceType = resourceType,
        ResourceId = resourceId?.ToString("D") ?? string.Empty,
        Result = result,
        ActorId = actorId?.ToString("D") ?? string.Empty,
        CorrelationId = correlationId?.ToString("D") ?? string.Empty,
        OccurredAt = occurredAt.ToString("O"),
        IpAddress = ipAddress ?? string.Empty
    };

    public static string NextCursor(Guid? next) => next?.ToString("D") ?? string.Empty;
}
