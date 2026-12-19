using System.Text.Json;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

public sealed record FlagReason(string Code, string Effect, string Text);
/// <summary>Offered: events / surveys and votes open to the member in the window (null = not reported or not applicable).</summary>
public sealed record FlagActivity(string Code, int? Current, int? Previous, int? Offered = null);
/// <summary>
/// What a classification was made from, kept with the flag so the page shows the same numbers. Association: the average
/// member the classifier compared it with (null before association comparison, or when nobody could be compared).
/// </summary>
public sealed record FlagFeatures(IReadOnlyList<FlagActivity> Activities, int PreviousTotal, int? DaysToTermEnd, bool AlreadyRenewed,
    bool DemoHistory = false, string? DemoDataset = null, AssociationAverages? Association = null);

public sealed record ClassifierReason(string Feature, string Effect, double Weight);
public sealed record ClassifiedMember(Guid CompanyId, EngagementClassification Classification, double? Probability, IReadOnlyList<ClassifierReason> Reasons);
/// <param name="Calibrated">The probability is calibrated: about that share of similar members did not renew (training data).</param>
public sealed record EngagementModelView(string ModelVersion, string Algorithm, double Threshold, bool Synthetic, DateTimeOffset TrainedAt,
    int TrainingRows, IReadOnlyDictionary<string, double> TestMetrics, double? AppliedThreshold = null, bool Calibrated = false);
public sealed record ClassificationBatch(EngagementModelView Model, IReadOnlyList<ClassifiedMember> Members);

/// <summary>The trained Logistic Regression / Random Forest classifier of the AI service.</summary>
public interface IEngagementClassifier
{
    /// <param name="threshold">The association's own alert threshold; null uses the model's.</param>
    /// <param name="association">The association's average member each member is compared with; null compares with an average member.</param>
    Task<ClassificationBatch> ClassifyAsync(Guid tenant, IReadOnlyList<MemberSignals> members, double? threshold, AssociationAverages? association,
        CancellationToken ct);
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
        // Only events and surveys/votes have counted opportunities; none is reported for an activity that did not apply.
        int? Offered(string code) => current.Activities.Single(a => a.Code == code) is { Available: true, Opportunities: { } n } ? (int)n : null;
        int? days = current.MembershipEndsAt is { } end ? EngagementFlagRules.DaysLeft(end, now) : null;
        var codes = MemberAssessmentContract.Codes;
        var previousTotal = codes.Sum(Previous);
        var signals = new MemberSignals(current.CompanyId, Current("EVENTS_ATTENDED"), Current("COMMUNITY_PARTICIPATIONS"),
            Current("B2B_POSTS_PUBLISHED"), Current("B2B_CONNECTIONS_MADE"), previousTotal, days, current.AlreadyRenewed,
            Offered("EVENTS_ATTENDED"), Offered("COMMUNITY_PARTICIPATIONS"));
        return (signals, new(codes.Select(c => new FlagActivity(c, Current(c), Previous(c), Offered(c))).ToArray(), previousTotal, days, current.AlreadyRenewed));
    }
}

/// <summary>
/// The association's average member saved by its last evaluation, read from the newest of the members' flags that
/// carries one. Flags stored before the comparison existed carry none (and no offered counts to rebuild it from).
/// </summary>
public static class EngagementPeers
{
    public static AssociationAverages? FromFlags(IEnumerable<MemberEngagementFlag> flags) =>
        flags.OrderByDescending(f => f.EvaluatedAt).Select(f => EngagementFlagJson.Features(f.FeaturesJson)?.Association)
            .FirstOrDefault(a => a is not null);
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

    private static readonly System.Globalization.CultureInfo Vietnamese = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");
    private static string Average(double value) => value.ToString("0.##", Vietnamese);

    public static FlagReason? Reason(ClassifierReason reason, FlagFeatures features)
    {
        var current = features.Activities.Sum(a => a.Current ?? 0);
        var peers = features.Association;
        if (Activities.TryGetValue(reason.Feature, out var activity))
        {
            var item = features.Activities.Single(a => a.Code == activity.Code);
            var count = item.Current ?? 0;
            // With the association's average, the reason says what the member is compared with.
            return (activity.Code, item.Offered, peers) switch
            {
                ("EVENTS_ATTENDED", { } offered, { } p) => new(reason.Feature, reason.Effect,
                    $"Tham dự {count}/{offered} sự kiện mở cho hội viên trong 30 ngày qua (trung bình hiệp hội {Average(p.EventsAttended)}/{Average(p.EventsOffered)})."),
                ("COMMUNITY_PARTICIPATIONS", { } offered, { } p) => new(reason.Feature, reason.Effect,
                    $"Tham gia {count}/{offered} khảo sát/biểu quyết trong 30 ngày qua (trung bình hiệp hội {Average(p.CommunityParticipations)}/{Average(p.CommunityOffered)})."),
                _ => new(reason.Feature, reason.Effect, $"{count} {activity.Label} trong 30 ngày qua.")
            };
        }
        int B2B() => features.Activities.Where(a => a.Code is "B2B_POSTS_PUBLISHED" or "B2B_CONNECTIONS_MADE").Sum(a => a.Current ?? 0);
        return reason.Feature switch
        {
            "b2b_vs_association" when peers is not null => new(reason.Feature, reason.Effect,
                $"{B2B()} bài đăng và kết nối giao thương trong 30 ngày qua (trung bình hiệp hội {Average(peers.B2BActivity)})."),
            "activity_vs_association" when peers is not null => new(reason.Feature, reason.Effect,
                $"Tổng {current} lượt hoạt động trong 30 ngày qua (trung bình hiệp hội {Average(peers.TotalActivity)} lượt)."),
            "activity_change" when current == 0 && features.PreviousTotal == 0 => new(reason.Feature, reason.Effect,
                "Không có hoạt động nào trong cả 60 ngày qua."),
            "activity_change" => new(reason.Feature, reason.Effect, current < features.PreviousTotal
                ? $"Hoạt động giảm: 30 ngày trước {features.PreviousTotal} lượt, 30 ngày qua {current} lượt."
                : $"Hoạt động giữ hoặc tăng: 30 ngày trước {features.PreviousTotal} lượt, 30 ngày qua {current} lượt."),
            "months_to_term_end" when features.DaysToTermEnd is { } days => new(reason.Feature, reason.Effect,
                reason.Effect == "RAISES" ? $"Kỳ hội viên sắp kết thúc: còn {days} ngày." : $"Kỳ hội viên còn {days} ngày mới kết thúc."),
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
