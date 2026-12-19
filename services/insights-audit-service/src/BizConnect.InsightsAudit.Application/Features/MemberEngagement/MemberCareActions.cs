using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Domain.Enums;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

/// <summary>Something open to the member now (event, survey or vote).</summary>
public sealed record OpenItem(Guid Id, string Title, DateTimeOffset? StartsAt, DateTimeOffset? ClosesAt);
/// <summary>An open need another member published to the association, in the member's industry.</summary>
public sealed record PeerNeed(Guid Id, string Title, string NeedType, string? CompanyName, string Industry);
public sealed record MemberTerm(DateTimeOffset? EndsAt, bool Renewed);
public sealed record CommunityOpenings(IReadOnlyList<OpenItem> Events, IReadOnlyList<OpenItem> Surveys, IReadOnlyList<OpenItem> Votes);
public sealed record TradeOpenings(int OwnActiveNeeds, IReadOnlyList<PeerNeed> PeerNeeds);
/// <summary>What the owners report now. A null part could not be read: its actions are left out, never guessed.</summary>
public sealed record MemberOpportunities(MemberTerm? Term, CommunityOpenings? Community, TradeOpenings? Trade);

public interface IMemberOpportunities
{
    Task<MemberOpportunities> ReadAsync(Guid tenant, Guid company, CancellationToken ct);
}

/// <param name="Because">The classifier's reason this action answers (null: useful, but not one of the member's reasons).</param>
public sealed record CareAction(string Code, string Title, string Detail, Guid? TargetId = null, DateTimeOffset? DueAt = null, string? Because = null);
/// <param name="Unavailable">Sources that could not be read: MEMBERSHIP, COMMUNITY, B2B.</param>
public sealed record MemberCareActionsView(Guid CompanyId, DateTimeOffset GeneratedAt, IReadOnlyList<CareAction> Items, IReadOnlyList<string> Unavailable);

/// <summary>
/// "Việc nên làm": fixed rules over real records (term end, open events, surveys, votes, business needs). No AI and no
/// estimate. An action that answers one of the member's classification reasons moves up, the strongest reason the most.
/// </summary>
public static class CareActionRules
{
    public const int MaxActions = 5;
    public const int MaxPerKind = 2;
    public const int RenewalWithinDays = 60;
    public const int RenewalUrgentDays = 30;

    private static readonly string[] Renewal = ["months_to_term_end"];
    private static readonly string[] Contact = ["activity_change", "activity_vs_association"];
    private static readonly string[] Events = ["events_attended"];
    private static readonly string[] Community = ["community_participations"];
    private static readonly string[] Trade = ["b2b_vs_association", "b2b_posts_published", "b2b_connections_made"];

    public static IReadOnlyList<CareAction> Build(MemberEngagementFlag? flag, MemberOpportunities open, DateTimeOffset now)
    {
        var features = flag is null ? null : EngagementFlagJson.Features(flag.FeaturesJson);
        var attention = flag?.Classification == EngagementClassification.NEEDS_ATTENTION;
        // Strongest first, as the classifier ordered them; only what raises the likelihood calls for an action.
        var reasons = attention ? EngagementFlagJson.Reasons(flag!.ReasonsJson).Where(r => r.Effect == "RAISES").ToArray() : [];
        var found = new List<(int Priority, CareAction Action)>();
        void Add(int priority, string[] answers, CareAction action)
        {
            var rank = Array.FindIndex(reasons, r => answers.Contains(r.Code));
            found.Add((priority + (rank < 0 ? 0 : Math.Max(10, 30 - 10 * rank)), rank < 0 ? action : action with { Because = reasons[rank].Text }));
        }

        // An expired member can still renew and stays on the list for that follow-up: nothing else comes first.
        if (open.Term is { Renewed: false, EndsAt: { } ended } && ended <= now)
            Add(130, Renewal, new("RENEWAL", "Liên hệ mời gia hạn lại", $"Kỳ hội viên đã kết thúc ngày {Day(ended)}, chưa gia hạn.", DueAt: ended));
        else if (open.Term is { Renewed: false, EndsAt: { } ends } && EngagementFlagRules.DaysLeft(ends, now) is var days and <= RenewalWithinDays)
            Add(days <= RenewalUrgentDays ? 100 : 70, Renewal, new("RENEWAL", "Liên hệ nhắc gia hạn hội viên",
                $"Kỳ hội viên kết thúc ngày {Day(ends)} ({(Local(ends).Date == Local(now).Date ? "hôm nay" : $"còn {days} ngày")}), chưa gia hạn.", DueAt: ends));

        if (attention && features?.Activities is { } activities && activities.Sum(a => a.Current ?? 0) is var current
            && (current == 0 || current < features.PreviousTotal))
            Add(60, Contact, new("CONTACT", "Gọi hỏi thăm hội viên",
                $"30 ngày qua có {current} lượt hoạt động, 30 ngày trước đó có {features.PreviousTotal} lượt."));

        if (open.Community is { } community)
        {
            foreach (var (item, i) in community.Votes.Take(MaxPerKind).Select((x, i) => (x, i)))
                Add(55 - 5 * i, Community, new("VOTE", $"Nhắc bỏ phiếu “{item.Title}”",
                    (item.ClosesAt is { } closes ? $"Đóng lúc {Moment(closes)}; " : "Đang mở; ") + "hội viên chưa bỏ phiếu.", item.Id, item.ClosesAt));
            foreach (var (item, i) in community.Events.Take(MaxPerKind).Select((x, i) => (x, i)))
                Add(50 - 5 * i, Events, new("EVENT", $"Mời tham dự “{item.Title}”",
                    (item.StartsAt is { } starts ? $"Bắt đầu lúc {Moment(starts)}; " : "") + "doanh nghiệp chưa đăng ký."
                    + (item.ClosesAt is { } closes ? $" Hạn đăng ký: {Moment(closes)}." : ""), item.Id, item.ClosesAt ?? item.StartsAt));
            foreach (var (item, i) in community.Surveys.Take(MaxPerKind).Select((x, i) => (x, i)))
                Add(45 - 5 * i, Community, new("SURVEY", $"Mời trả lời khảo sát “{item.Title}”",
                    (item.ClosesAt is { } closes ? $"Đóng lúc {Moment(closes)}; " : "Đang mở; ") + "doanh nghiệp chưa trả lời.", item.Id, item.ClosesAt));
        }

        // A null count means the package gives the member no B2B access: suggesting it would be a dead end.
        var trades = features?.Activities is not { } all || all.Any(a => a.Code.StartsWith("B2B_", StringComparison.Ordinal) && a.Current is not null);
        if (trades && open.Trade is { } trade)
        {
            foreach (var (need, i) in trade.PeerNeeds.Take(MaxPerKind).Select((x, i) => (x, i)))
                Add(40 - 5 * i, Trade, new("TRADE_MATCH", $"Giới thiệu bài {(need.NeedType == "SELL" ? "bán" : "mua")} “{need.Title}”",
                    $"{need.CompanyName ?? "Một hội viên khác"} đang đăng trong hiệp hội, cùng ngành {need.Industry}.", need.Id));
            if (trade.OwnActiveNeeds == 0)
                Add(30, Trade, new("TRADE_POST", "Hướng dẫn đăng nhu cầu mua bán",
                    "Doanh nghiệp chưa có bài mua hoặc bán nào đang mở trong hiệp hội."));
        }
        return found.OrderByDescending(x => x.Priority).ThenBy(x => x.Action.DueAt ?? DateTimeOffset.MaxValue).ThenBy(x => x.Action.Title, StringComparer.Ordinal)
            .Take(MaxActions).Select(x => x.Action).ToArray();
    }

    private static DateTimeOffset Local(DateTimeOffset value) => value.ToOffset(TimeSpan.FromHours(7));
    private static string Day(DateTimeOffset value) => Local(value).ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
    private static string Moment(DateTimeOffset value) => Local(value).ToString("HH:mm dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
}
