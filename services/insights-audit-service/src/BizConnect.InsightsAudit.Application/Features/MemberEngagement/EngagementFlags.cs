using System.Text.Json;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

public sealed record FlagReason(string Code, string Effect, string Text);
public sealed record FlagActivity(string Code, int? Current, int? Previous);
/// <summary>What a classification was made from, kept with the flag so the page shows the same numbers.</summary>
public sealed record FlagFeatures(IReadOnlyList<FlagActivity> Activities, int PreviousTotal, int? DaysToTermEnd, bool AlreadyRenewed,
    bool DemoHistory = false, string? DemoDataset = null);

public sealed record ClassifierReason(string Feature, string Effect, double Weight);
public sealed record ClassifiedMember(Guid CompanyId, EngagementClassification Classification, double? Probability, IReadOnlyList<ClassifierReason> Reasons);
public sealed record EngagementModelView(string ModelVersion, string Algorithm, double Threshold, bool Synthetic, DateTimeOffset TrainedAt,
    int TrainingRows, IReadOnlyDictionary<string, double> TestMetrics, double? AppliedThreshold = null);
public sealed record ClassificationBatch(EngagementModelView Model, IReadOnlyList<ClassifiedMember> Members);

/// <summary>The trained Logistic Regression / Random Forest classifier of the AI service.</summary>
public interface IEngagementClassifier
{
    /// <param name="threshold">The association's own alert threshold; null uses the model's.</param>
    Task<ClassificationBatch> ClassifyAsync(Guid tenant, IReadOnlyList<MemberSignals> members, double? threshold, CancellationToken ct);
}

public interface IEngagementFlagStore
{
    Task<IReadOnlyDictionary<Guid, MemberEngagementFlag>> LatestAsync(Guid tenant, CancellationToken ct);
    Task<MemberEngagementFlag?> LatestForAsync(Guid tenant, Guid company, CancellationToken ct);
    Task<EngagementEvaluation?> LastEvaluationAsync(Guid tenant, CancellationToken ct);
    /// <summary>Replaces the day's evaluation and preserves existing flags for members skipped in the rerun.</summary>
    Task SaveAsync(EngagementEvaluation evaluation, IReadOnlyList<MemberEngagementFlag> flags, IReadOnlySet<Guid> skipped, CancellationToken ct);
    Task MarkAlertedAsync(IReadOnlyList<Guid> flagIds, DateTimeOffset at, CancellationToken ct);
    Task<IReadOnlyList<Guid>> KnownTenantsAsync(CancellationToken ct);
}

/// <summary>In-app alert to the association's administrators about members that newly need attention.</summary>
public interface IEngagementAlerts
{
    Task NotifyAsync(Guid tenant, DateOnly period, IReadOnlyList<string> companyNames, int count, CancellationToken ct);
}

public sealed record EngagementEvaluationResult(Guid TenantId, DateTimeOffset EvaluatedAt, int Members, int NeedsAttention,
    int InsufficientData, int Skipped, int NewlyFlagged, string? ModelVersion);

public sealed record EngagementFlagView(EngagementClassification Classification, double? Probability, IReadOnlyList<FlagReason> Reasons,
    IReadOnlyList<FlagActivity> Activities, int? DaysToTermEnd, bool AlreadyRenewed, DateTimeOffset EvaluatedAt);

/// <summary>Association-wide view: how many members need attention, are expiring or took part, now and a month earlier.</summary>
public sealed record EngagementSummary(int Members, int NeedsAttention, int Normal, int InsufficientData, int NotEvaluated,
    int ExpiringSoon, int ActiveMembers, int ActiveMembersPrevious, int? NeedsAttentionPrevious, DateTimeOffset? LastEvaluatedAt);

public sealed record EngagementQuery(EngagementClassification? Classification = null, string Sort = EngagementSort.Name);

public static class EngagementSort
{
    public const string Name = "name", Attention = "attention", TermEnd = "term_end";
    public static bool Valid(string? value) => value is Name or Attention or TermEnd;
}

public static class EngagementSignals
{
    /// <summary>Counts of the window ending now and of the thirty days before it; an activity that did not apply is null.</summary>
    public static (MemberSignals Signals, FlagFeatures Features) From(MemberAssessmentFacts current, MemberAssessmentFacts previous, DateTimeOffset now)
    {
        int? Current(string code) => current.Activities.Single(a => a.Code == code) is var a && a.Available ? (int)a.Count : null;
        int Previous(string code) => (int)previous.Activities.Single(a => a.Code == code).Count;
        int? days = current.MembershipEndsAt is { } end ? Math.Max(0, (int)Math.Ceiling((end - now).TotalDays)) : null;
        var codes = MemberAssessmentContract.Codes;
        var previousTotal = codes.Sum(Previous);
        var signals = new MemberSignals(current.CompanyId, Current("EVENTS_ATTENDED"), Current("COMMUNITY_PARTICIPATIONS"),
            Current("B2B_POSTS_PUBLISHED"), Current("B2B_CONNECTIONS_MADE"), previousTotal, days, current.AlreadyRenewed);
        return (signals, new(codes.Select(c => new FlagActivity(c, Current(c), Previous(c))).ToArray(), previousTotal, days, current.AlreadyRenewed));
    }
}

/// <summary>Vietnamese reasons from the classifier's strongest features, quoting the member's own numbers.</summary>
public static class EngagementFlagText
{
    private static readonly Dictionary<string, (string Code, string Label)> Activities = new()
    {
        ["events_attended"] = ("EVENTS_ATTENDED", "sự kiện đã tham dự"),
        ["community_participations"] = ("COMMUNITY_PARTICIPATIONS", "lượt khảo sát/biểu quyết"),
        ["b2b_posts_published"] = ("B2B_POSTS_PUBLISHED", "bài đăng giao thương"),
        ["b2b_connections_made"] = ("B2B_CONNECTIONS_MADE", "kết nối giao thương mới"),
    };

    public static FlagReason Decided(string reason) => reason == EngagementFlagRules.AlreadyRenewed
        ? new(reason, "LOWERS", "Đã gia hạn kỳ hội viên tiếp theo.")
        : new(reason, "NONE", "Trong 30 ngày qua không có hoạt động nào áp dụng cho hội viên, chưa đủ dữ liệu để phân loại.");

    public static FlagReason? Reason(ClassifierReason reason, FlagFeatures features)
    {
        var current = features.Activities.Sum(a => a.Current ?? 0);
        if (Activities.TryGetValue(reason.Feature, out var activity))
        {
            var count = features.Activities.Single(a => a.Code == activity.Code).Current ?? 0;
            return new(reason.Feature, reason.Effect, $"{count} {activity.Label} trong 30 ngày qua.");
        }
        return reason.Feature switch
        {
            "activity_change" => new(reason.Feature, reason.Effect, current < features.PreviousTotal
                ? $"Hoạt động giảm: 30 ngày trước {features.PreviousTotal} lượt, 30 ngày qua {current} lượt."
                : $"Hoạt động giữ hoặc tăng: 30 ngày trước {features.PreviousTotal} lượt, 30 ngày qua {current} lượt."),
            "months_to_term_end" => new(reason.Feature, reason.Effect, features.DaysToTermEnd is { } days
                ? $"Kỳ hội viên kết thúc sau {days} ngày." : "Chưa có ngày kết thúc kỳ hội viên."),
            _ => null
        };
    }
}

public static class EngagementFlagJson
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static string Write<T>(T value) => JsonSerializer.Serialize(value, Json);
    public static FlagFeatures? Features(string json) { try { return JsonSerializer.Deserialize<FlagFeatures>(json, Json); } catch (JsonException) { return null; } }
    public static IReadOnlyList<FlagReason> Reasons(string json) { try { return JsonSerializer.Deserialize<FlagReason[]>(json, Json) ?? []; } catch (JsonException) { return []; } }
    public static EngagementModelView? Model(string? json) { if (json is null) return null; try { return JsonSerializer.Deserialize<EngagementModelView>(json, Json); } catch (JsonException) { return null; } }
}
