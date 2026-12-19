using System.Text.Json;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

public sealed record FlagReason(string Code, string Effect, string Text);
public sealed record FlagActivity(string Code, int? Current, int? Previous, int? Opportunities = null, int? Older = null);
/// <summary>What a classification was made from, kept with the flag so the page shows the same numbers.</summary>
public sealed record FlagFeatures(IReadOnlyList<FlagActivity> Activities, int PreviousTotal, int? DaysToTermEnd, bool AlreadyRenewed,
    bool DemoHistory = false, string? DemoDataset = null);

public sealed record ClassifierReason(string Feature, string Effect, double Weight);
public sealed record ClassifiedMember(Guid CompanyId, EngagementClassification Classification, double? Probability, IReadOnlyList<ClassifierReason> Reasons);
public sealed record EngagementModelView(string ModelVersion, double Threshold, bool Synthetic, DateTimeOffset TrainedAt,
    int TrainingRows, IReadOnlyDictionary<string, double> TestMetrics, double? AppliedThreshold = null);
public sealed record ClassificationBatch(EngagementModelView Model, IReadOnlyList<ClassifiedMember> Members);

/// <summary>The trained Logistic Regression classifier of the AI service.</summary>
public interface IEngagementClassifier
{
    /// <param name="threshold">The association's own alert threshold; null uses the model's.</param>
    Task<ClassificationBatch> ClassifyAsync(Guid tenant, IReadOnlyList<MemberSignals> members, double? threshold, CancellationToken ct);
}

public interface IEngagementFlagStore
{
    /// <summary>The latest flag of each of these members (a member skipped in later runs keeps its earlier flag).</summary>
    Task<IReadOnlyDictionary<Guid, MemberEngagementFlag>> LatestAsync(Guid tenant, IReadOnlyCollection<Guid> companies, CancellationToken ct);
    Task<MemberEngagementFlag?> LatestForAsync(Guid tenant, Guid company, CancellationToken ct);
    Task<EngagementEvaluation?> LastEvaluationAsync(Guid tenant, CancellationToken ct);
    /// <summary>Replaces the day's evaluation and preserves existing flags for members skipped in the rerun.</summary>
    Task SaveAsync(EngagementEvaluation evaluation, IReadOnlyList<MemberEngagementFlag> flags, IReadOnlySet<Guid> skipped, CancellationToken ct);
    /// <summary>
    /// Replaces one member's flag of the day and attaches it to the association's latest evaluation, leaving the other
    /// members and the evaluation time as they were. False when the association has never been evaluated.
    /// </summary>
    Task<bool> ReplaceMemberAsync(MemberEngagementFlag flag, CancellationToken ct);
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

/// <summary>
/// Result of "Làm mới dữ liệu". <c>Refreshed</c> is false when the data was refreshed less than 30 seconds ago (or another
/// refresh of the association is running); <c>EvaluatedAt</c> then says when. <c>Evaluation</c> is set for the association.
/// </summary>
/// <summary>How many members an evaluation reads at once from the owner services (1 = one after another).</summary>
public sealed record EngagementEvaluationOptions(int MaxParallelReads)
{
    public static readonly EngagementEvaluationOptions Sequential = new(1);
}

public sealed record EngagementRefreshResult(bool Refreshed, DateTimeOffset? EvaluatedAt, EngagementEvaluationResult? Evaluation = null);

public sealed record EngagementFlagView(EngagementClassification Classification, double? Probability, IReadOnlyList<FlagReason> Reasons,
    IReadOnlyList<FlagActivity> Activities, int? DaysToTermEnd, bool AlreadyRenewed, DateTimeOffset EvaluatedAt)
{
    public int CarePriority => Classification != EngagementClassification.NEEDS_ATTENTION || AlreadyRenewed ? 0
        : DaysToTermEnd switch { <= 7 => 3, <= 30 => 2, _ => 1 };
}

/// <summary>Association-wide view: how many members need attention, are expiring or took part, now and a month earlier.</summary>
public sealed record EngagementSummary(int Members, int NeedsAttention, int Normal, int InsufficientData, int NotEvaluated,
    int ExpiringSoon, int ActiveMembers, int ActiveMembersPrevious, int? NeedsAttentionPrevious, DateTimeOffset? LastEvaluatedAt);

public sealed record EngagementQuery(EngagementClassification? Classification = null, string Sort = EngagementSort.Name);

public static class EngagementSort
{
    public const string Name = "name", Attention = "attention", TermEnd = "term_end", Priority = "priority";
    public static bool Valid(string? value) => value is Name or Attention or TermEnd or Priority;
}

public static class EngagementSignals
{
    /// <summary>Compare three consecutive 30-day windows. Missing history stays unknown.</summary>
    public static async Task<(MemberSignals Signals, FlagFeatures Features)> ReadHistoryAsync(
        IEngagementAssessmentFacts facts, MemberAssessmentFacts current, DateTimeOffset now, CancellationToken ct)
    {
        var previous = await facts.ReadAsync(current.TenantId, current.CompanyId, false, Guid.NewGuid(), ct, current.WindowStart);
        MemberAssessmentFacts? older = null;
        if (current.JoinedAt is null || current.JoinedAt <= current.WindowEnd.AddDays(-90))
        {
            try
            {
                older = await facts.ReadAsync(current.TenantId, current.CompanyId, false, Guid.NewGuid(), ct, current.WindowEnd.AddDays(-60));
            }
            catch (InsightsFailure error)
                when (error.Kind == InsightsFailureKind.Unavailable)
            {
                // The optional third window must not erase a usable current assessment.
            }
        }
        return From(current, previous, now, older);
    }

    public static (MemberSignals Signals, FlagFeatures Features) From(MemberAssessmentFacts current, MemberAssessmentFacts previous, DateTimeOffset now, MemberAssessmentFacts? older = null)
    {
        int? Current(string code) => current.Activities.Single(a => a.Code == code) is var a && a.Available ? (int)a.Count : null;
        int? Previous(string code) => previous.Activities.Single(a => a.Code == code) is { Available: true } item ? (int)item.Count : null;
        int? days = current.MembershipEndsAt is { } end ? Math.Max(0, (int)Math.Ceiling((end - now).TotalDays)) : null;
        var codes = MemberAssessmentContract.Codes;
        var previousTotal = codes.Sum(code => Previous(code) ?? 0);
        int? Opportunities(string code) => current.Activities.Single(a => a.Code == code) is { Available: true, Opportunities: > 0 } item
            ? (int?)item.Opportunities : null;
        int? age = current.JoinedAt is { } joined ? Math.Max(0, (int)(current.WindowEnd - joined).TotalDays) : null;
        int? Older(string code) => older?.Activities.Single(a => a.Code == code) is { Available: true } item ? (int)item.Count : null;
        var olderTotal = older?.Activities.Any(a => a.Available) == true ? codes.Sum(code => Older(code) ?? 0) : (int?)null;
        var signals = new MemberSignals(current.CompanyId, Current("EVENTS_ATTENDED"), Current("COMMUNITY_PARTICIPATIONS"),
            Current("B2B_POSTS_PUBLISHED"), Current("B2B_CONNECTIONS_MADE"), previousTotal, days, current.AlreadyRenewed,
            Opportunities("EVENTS_ATTENDED"), Opportunities("COMMUNITY_PARTICIPATIONS"), olderTotal, age);
        return (signals, new(codes.Select(c => new FlagActivity(c, Current(c), Previous(c), Opportunities(c), Older(c))).ToArray(), previousTotal, days, current.AlreadyRenewed));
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

    public static FlagReason Decided(string reason) => reason == EngagementFlagRules.NewMember
        ? new(reason, "NONE", "Hội viên mới tham gia chưa đủ 7 ngày để đánh giá.")
        : reason == EngagementFlagRules.ConnectionsOnly
        ? new(reason, "NONE", "Chỉ có dữ liệu kết nối B2B trong 30 ngày qua, chưa đủ để đánh giá khả năng gia hạn.")
        : reason == EngagementFlagRules.AlreadyRenewed
        ? new(reason, "LOWERS", "Đã gia hạn kỳ hội viên tiếp theo.")
        : new(reason, "NONE", "Trong 30 ngày qua không có hoạt động nào áp dụng cho hội viên, chưa đủ dữ liệu để phân loại.");

    private static FlagReason? Rate(ClassifierReason reason, FlagFeatures features)
    {
        var events = reason.Feature == "event_rate";
        var activity = features.Activities.Single(a => a.Code == (events ? "EVENTS_ATTENDED" : "COMMUNITY_PARTICIPATIONS"));
        return activity.Opportunities is > 0 ? new(reason.Feature, reason.Effect,
            $"Đã tham gia {activity.Current}/{activity.Opportunities} {(events ? "sự kiện" : "khảo sát và biểu quyết")} trong 30 ngày qua.") : null;
    }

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
            "event_rate" or "community_rate" => Rate(reason, features),
            "long_change" => new(reason.Feature, reason.Effect,
                $"Hoạt động qua 3 kỳ 30 ngày, từ cũ đến mới: {features.Activities.Sum(a => a.Older ?? 0)}, {features.PreviousTotal}, {current} lượt."),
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

/// <summary>One member's stored result, shared by the association evaluation and the single-member refresh.</summary>
public static class EngagementFlagRow
{
    /// <summary>What to store for an observed member, or null when the classifier returned nothing for it.</summary>
    public static (EngagementClassification Classification, double? Probability, IReadOnlyList<FlagReason> Reasons)? Outcome(
        (EngagementClassification Classification, string Reason)? decision, ClassifiedMember? result, bool collectingOnly, FlagFeatures features)
    {
        if (decision is { } decided)
            return (decided.Classification, null, [EngagementFlagText.Decided(decided.Reason)]);
        if (result is not null)
            return (result.Classification, result.Probability,
                result.Reasons.Select(r => EngagementFlagText.Reason(r, features)).OfType<FlagReason>().ToArray());
        if (collectingOnly)
            return (EngagementClassification.INSUFFICIENT_DATA, null,
                [new FlagReason("MODEL_NOT_READY", "NONE", "Đã ghi nhận số liệu; chưa có mô hình đủ điều kiện để phân loại.")]);
        return null;
    }

    public static MemberEngagementFlag Create(Guid evaluationId, EngagementMember member, DateTimeOffset now, FlagFeatures features,
        (EngagementClassification Classification, double? Probability, IReadOnlyList<FlagReason> Reasons) outcome) => new()
    {
        FlagId = Guid.NewGuid(), EvaluationId = evaluationId, TenantId = member.TenantId, CompanyId = member.CompanyId,
        MembershipId = member.MembershipId, PeriodDate = EngagementFlagRules.PeriodDate(now), Classification = outcome.Classification,
        Probability = outcome.Probability is { } p ? Math.Round((decimal)p, 4) : null, EvaluatedAt = now,
        FeaturesJson = EngagementFlagJson.Write(features), ReasonsJson = EngagementFlagJson.Write(outcome.Reasons)
    };
}
