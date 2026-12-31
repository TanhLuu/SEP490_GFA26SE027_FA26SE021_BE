using System.Globalization;
using System.Text.RegularExpressions;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Application.Features.MemberEngagement;

/// <summary>Something the member can still join. At is the start of an EVENT, or the close of a SURVEY or VOTE.</summary>
public sealed record OpenActivity(string Kind, string Title, DateTimeOffset? At);

/// <summary>Real events, surveys and votes this member has not joined yet, read from Community-Event.</summary>
public interface IMemberOpenActivities
{
    /// <summary>Empty when the owner cannot answer: the suggestions are then written without naming one.</summary>
    Task<IReadOnlyList<OpenActivity>> ReadAsync(Guid tenant, Guid company, Guid membership, Guid correlation, CancellationToken ct);
}

/// <summary>One thing to take care of: what was recorded, what the association can do, and the activity it names.</summary>
public sealed record CareFocus(string Topic, string Situation, string Action, string? Occasion = null);

/// <summary>What the AI puts into words. The rules below choose it, so the model never judges a member itself.</summary>
public sealed record MemberCare(IReadOnlyList<string> Insights, IReadOnlyList<CareFocus> Focus);

/// <summary>Adds the care points to a member's facts, just before they are given to the AI.</summary>
public sealed class MemberCareReader(IMemberOpenActivities open, TimeProvider clock)
{
    public async Task<MemberAssessmentFacts> WithCareAsync(MemberAssessmentFacts facts, Domain.Entities.MemberEngagementFlag? flag, Guid correlation, CancellationToken ct)
    {
        var known = MemberAssessmentContract.WithClassification(facts, flag);
        // Last month's counts are the ones the page shows: they were stored with the classification.
        var history = known.ModelClassification is null ? null : EngagementFlagJson.Features(flag!.FeaturesJson);
        var items = await open.ReadAsync(facts.TenantId, facts.CompanyId, facts.MembershipId, correlation, ct);
        return known with { Care = MemberCareRules.Build(known, history, items, clock.GetUtcNow()) };
    }
}

public static class MemberCareRules
{
    public const int MaxFocus = 3;
    public const int NewMemberDays = 30;
    private const string Events = "EVENTS_ATTENDED", Community = "COMMUNITY_PARTICIPATIONS", Posts = "B2B_POSTS_PUBLISHED", Connections = "B2B_CONNECTIONS_MADE";
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);

    private sealed record Level(string Code, int Now, int? Before, int? Opportunities, bool Available)
    {
        public bool Stopped => Available && Now == 0 && Before > 0;
        public bool Less => Available && Now > 0 && Before > Now;
        public bool More => Now > 0 && Before < Now;
        public bool Missed => Available && Now == 0 && !(Before > 0);
    }

    public static MemberCare Build(MemberAssessmentFacts facts, FlagFeatures? history, IReadOnlyList<OpenActivity> open, DateTimeOffset now)
    {
        var levels = MemberAssessmentContract.Codes.ToDictionary(code => code, code =>
        {
            var activity = facts.Activities.Single(a => a.Code == code);
            return new Level(code, (int)activity.Count, history?.Activities.FirstOrDefault(a => a.Code == code)?.Previous,
                (int?)activity.Opportunities, activity.Available);
        });
        var isNew = facts.JoinedAt is { } joined && joined > now.AddDays(-NewMemberDays);
        int? days = facts.MembershipEndsAt is { } end ? (int)Math.Ceiling((end - now).TotalDays) : null;
        var ending = !facts.AlreadyRenewed && days is > 0 and <= EngagementFlagRules.ExpiringWithinDays;
        var focus = Focus(facts, levels, new Queue<OpenActivity>(open.Where(o => o.Kind == "EVENT")),
            new Queue<OpenActivity>(open.Where(o => o.Kind is "SURVEY" or "VOTE")), isNew, ending ? days : null);
        return new(Insights(facts, levels, isNew, ending), focus);
    }

    private static List<CareFocus> Focus(MemberAssessmentFacts facts, Dictionary<string, Level> levels, Queue<OpenActivity> events,
        Queue<OpenActivity> questions, bool isNew, int? daysToEnd)
    {
        var ranked = new List<(int Rank, Func<CareFocus> Make)>();
        void Add(int rank, Func<CareFocus> make) => ranked.Add((rank, make));

        if (daysToEnd is { } days)
            Add(0, () => new("MEMBERSHIP_ENDING", $"kỳ hội viên còn {days} ngày và chưa gia hạn",
                $"Liên hệ hỏi nhu cầu và hướng dẫn hội viên gia hạn trước ngày {Date(facts.MembershipEndsAt!.Value)}"));
        if (facts.OverdueInvoices is > 0)
            Add(1, () => new("OVERDUE_INVOICE", $"hội viên có {facts.OverdueInvoices} hóa đơn quá hạn",
                "Đối chiếu và nhắc hội viên về hóa đơn quá hạn"));
        if (isNew)
            Add(2, () => new("NEW_MEMBER", $"hội viên mới tham gia từ ngày {Date(facts.JoinedAt!.Value)}",
                "Liên hệ chào mừng, hướng dẫn hội viên đăng ký sự kiện và đăng bài giao thương"));

        int Rank(Level level, int missed) => level.Stopped ? 3 : level.Less ? 5 : missed;
        var (attended, answered, posted, connected) = (levels[Events], levels[Community], levels[Posts], levels[Connections]);
        if (attended.Stopped || attended.Less || attended.Missed && attended.Opportunities > 0)
            Add(Rank(attended, 4), () => Event(attended, events));
        if (answered.Stopped || answered.Less || answered.Missed && answered.Opportunities > 0)
            Add(Rank(answered, 4), () => Question(answered, questions));
        if (!isNew && (posted.Stopped || posted.Less || posted.Missed))
            Add(Rank(posted, 7), () => new("B2B_POSTS", Change(posted, "đăng", "bài giao thương"),
                $"Đề nghị hội viên đăng bài chào bán hoặc nhu cầu mua mới{Industry(facts)}, hiệp hội hỗ trợ soạn nội dung"));
        if (!isNew && (connected.Stopped || connected.Less || connected.Missed))
            // Posts without a partner are worth more attention than a member who does not trade at all.
            Add(Rank(connected, posted.Now > 0 || facts.ActiveSellPosts > 0 ? 6 : 8), () => new("B2B_CONNECTIONS", Change(connected, "có", "kết nối mới"),
                $"Giới thiệu hội viên với doanh nghiệp trong hiệp hội có nhu cầu{Industry(facts)}"));

        // Activities of the same rank keep the page's order.
        var chosen = ranked.Select((item, index) => (item, index)).OrderBy(x => x.item.Rank).ThenBy(x => x.index)
            .Take(MaxFocus).Select(x => x.item.Make()).ToList();
        if (chosen.Count == 0) chosen.Add(Keep(levels.Values, events));
        return chosen;
    }

    private static CareFocus Event(Level level, Queue<OpenActivity> events)
    {
        var situation = level.Missed ? $"30 ngày qua có {level.Opportunities} sự kiện nhưng hội viên chưa dự buổi nào" : Change(level, "dự", "sự kiện");
        return events.TryDequeue(out var next)
            ? new("EVENTS", situation, $"Gửi lời mời riêng dự sự kiện {Quoted(next)}{When(next, " ngày")}", Title(next))
            : new("EVENTS", situation, "Hỏi hội viên chủ đề và khung giờ sự kiện phù hợp để mời ở lần tổ chức tới");
    }

    private static CareFocus Question(Level level, Queue<OpenActivity> questions)
    {
        var situation = level.Missed ? $"30 ngày qua có {level.Opportunities} khảo sát, biểu quyết nhưng hội viên chưa tham gia lần nào"
            : Change(level, "tham gia", "khảo sát, biểu quyết");
        return questions.TryDequeue(out var next)
            ? new("COMMUNITY", situation, (next.Kind == "VOTE" ? "Nhắc hội viên bỏ phiếu biểu quyết " : "Nhắc hội viên trả lời khảo sát ") + Quoted(next) + When(next, " trước ngày"), Title(next))
            : new("COMMUNITY", situation, "Hỏi hội viên muốn góp ý về nội dung nào để đưa vào khảo sát tới");
    }

    private static CareFocus Keep(IEnumerable<Level> levels, Queue<OpenActivity> events)
    {
        if (levels.All(l => l.Now == 0))
        {
            // Nothing could be measured (for example a term that has just begun), so there is nothing to thank for either.
            const string quiet = "30 ngày qua chưa ghi nhận hoạt động nào của hội viên";
            return events.TryDequeue(out var first)
                ? new("KEEP", quiet, $"Gửi lời mời riêng dự sự kiện {Quoted(first)}{When(first, " ngày")}", Title(first))
                : new("KEEP", quiet, "Liên hệ hỏi hội viên cần hiệp hội hỗ trợ gì");
        }
        const string situation = "hội viên đang tham gia đều, không có hoạt động nào giảm";
        return events.TryDequeue(out var next)
            ? new("KEEP", situation, $"Mời hội viên dự và chia sẻ kinh nghiệm tại sự kiện {Quoted(next)}{When(next, " ngày")}", Title(next))
            : new("KEEP", situation, "Gửi lời cảm ơn và hỏi hội viên có cần hiệp hội hỗ trợ thêm gì không");
    }

    /// <summary>One sentence on the overall picture, and one on what matters most when it says something new.</summary>
    private static List<string> Insights(MemberAssessmentFacts facts, Dictionary<string, Level> levels, bool isNew, bool ending)
    {
        var all = levels.Values.ToArray();
        var (attended, answered, posted, connected) = (levels[Events], levels[Community], levels[Posts], levels[Connections]);
        var shared = attended.Now > 0 || answered.Now > 0;
        var trading = posted.Now > 0 || connected.Now > 0;
        var falling = all.Where(l => l.Stopped || l.Less).ToArray();
        var rising = all.Where(l => l.More).ToArray();
        string Names(IEnumerable<Level> items) => string.Join(", ", items.Take(2).Select(l => Label(l.Code)));

        var insights = new List<string>();
        var toldFalling = false;
        if (isNew)
            insights.Add(shared || trading ? "Hội viên mới tham gia nhưng đã bắt đầu có hoạt động, nên được khuyến khích tiếp"
                : "Hội viên mới tham gia và chưa có hoạt động nào, đây là giai đoạn cần được hướng dẫn");
        else if (!shared && !trading)
        {
            toldFalling = true;
            insights.Add(falling.Length > 0 ? "Hội viên đã dừng mọi hoạt động trong 30 ngày qua, trong khi tháng trước vẫn còn tham gia"
                : all.All(l => l.Before is 0) ? "Hai tháng liền chưa ghi nhận hoạt động nào của hội viên"
                : "Chưa ghi nhận hoạt động nào của hội viên trong 30 ngày qua");
        }
        else if (rising.Length > 0 && falling.Length > 0)
        {
            toldFalling = true;
            insights.Add($"So với tháng trước, hội viên tích cực hơn ở việc {Names(rising)} nhưng giảm ở việc {Names(falling)}");
        }
        else if (shared && !trading && (posted.Available || connected.Available))
            insights.Add("Hội viên vẫn góp mặt ở hoạt động chung của hiệp hội nhưng chưa tận dụng kênh giao thương");
        else if (trading && !shared && (attended.Available || answered.Available))
            insights.Add("Hội viên vẫn giao thương nhưng không góp mặt ở hoạt động chung của hiệp hội");
        else if (rising.Length > 0)
            insights.Add($"Hội viên đang tích cực hơn tháng trước, rõ nhất là việc {Names(rising)}");
        else if (falling.Length > 0)
            insights.Add("Hội viên vẫn tham gia nhưng đang chậm lại so với tháng trước");
        else insights.Add(all.Any(l => l.Before is not null) ? "Hội viên giữ mức tham gia ổn định so với tháng trước" : "Hội viên vẫn đang tham gia hoạt động của hiệp hội");

        if (ending)
            insights.Add(!shared && !trading ? "Kỳ hội viên sắp hết trong lúc hội viên không có hoạt động nào, nên cần liên hệ sớm"
                : falling.Length > 0 ? "Kỳ hội viên sắp hết trong lúc mức tham gia đang giảm, nên cần liên hệ sớm"
                : "Kỳ hội viên sắp hết trong lúc mức tham gia vẫn tốt, đây là lúc thuận lợi để trao đổi gia hạn");
        else if (!toldFalling && falling.Length > 0)
            insights.Add($"Điểm cần chú ý nhất là việc {Label((falling.FirstOrDefault(l => l.Stopped) ?? falling[0]).Code)} "
                + (falling.Any(l => l.Stopped) ? "đã dừng lại" : "ít hơn tháng trước"));
        else if (posted.Now > 0 && connected is { Available: true, Now: 0 })
            insights.Add("Hội viên có đăng bài giao thương nhưng chưa có kết nối mới, nên cần thêm doanh nghiệp biết đến");
        return insights;
    }

    private static string Label(string code) => code switch
    {
        Events => "dự sự kiện",
        Community => "trả lời khảo sát, biểu quyết",
        Posts => "đăng bài giao thương",
        _ => "kết nối với doanh nghiệp khác"
    };

    private static string Change(Level level, string verb, string noun) =>
        level.Stopped ? $"tháng trước {verb} {level.Before} {noun} nhưng 30 ngày qua không {verb} {noun} nào"
        : level.Less ? $"30 ngày qua chỉ {verb} {level.Now} {noun}, trong khi tháng trước {verb} {level.Before}"
        : level.Before is 0 ? $"hai tháng liền chưa {verb} {noun} nào" : $"30 ngày qua chưa {verb} {noun} nào";

    private static string Industry(MemberAssessmentFacts facts) =>
        facts.Industries.Select(Clean).FirstOrDefault(x => x.Length is > 0 and <= 80) is { } name ? " về " + char.ToLower(name[0], CultureInfo.InvariantCulture) + name[1..] : "";

    private static string Date(DateTimeOffset at) => at.ToOffset(Vietnam).ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    private static string When(OpenActivity item, string before) => item.At is { } at ? $"{before} {Date(at)}" : "";
    private static string Quoted(OpenActivity item) => $"“{Title(item)}”";
    private static string Title(OpenActivity item) => Clean(item.Title) is { Length: > 120 } text ? text[..120].TrimEnd() : Clean(item.Title);
    // Titles are typed by people: keep one line and leave out the marks used to quote them.
    private static string Clean(string text) => Regex.Replace(Regex.Replace(text, "[\"“”<>\\[\\]{}|`*]", " "), @"\s+", " ").Trim();
}
