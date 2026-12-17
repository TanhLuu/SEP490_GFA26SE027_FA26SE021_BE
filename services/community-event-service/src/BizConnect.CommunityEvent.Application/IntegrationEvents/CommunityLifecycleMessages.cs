using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Enums;
using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.IntegrationEvents;
public static class CommunityLifecycleMessages
{
    public const string Kind = "CommunityLifecycleNotice";
    public static OutboxMessage VotingMissedStart(VotingSession session, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(session.TenantId, session.VotingSessionId, "VOTING_SESSION",
            $"{session.Title}: {session.CancellationReason}", "VOTING_UPDATED", [session.CreatedByAccountId],
            1, id, now, "Phiên biểu quyết đã bị hủy tự động"), now);
    }

    public static OutboxMessage Voting(VotingSession session, bool published, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(session.TenantId, session.VotingSessionId, "VOTING_SESSION", session.Title, published ? "VOTING_RESULTS_PUBLISHED" : "VOTING_OPENED", [], 1, id, published || session.OpensAt < now ? now : session.OpensAt), now);
    }

    /// <summary>Something changed in an open voting session (cancelled or closed early): every eligible voter is told why.</summary>
    public static OutboxMessage VotingUpdate(VotingSession session, string detail, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(session.TenantId, session.VotingSessionId, "VOTING_SESSION", $"{session.Title}: {detail}", "VOTING_UPDATED", [], 1, id, now), now);
    }

    /// <summary>An open survey was cancelled: its audience is told why.</summary>
    public static OutboxMessage SurveyUpdate(BizConnect.CommunityEvent.Domain.Surveys.Survey survey, string detail, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(survey.TenantId, survey.SurveyId, "SURVEY", $"{survey.Title}: {detail}", "SURVEY_UPDATED", [], 1, id, now), now);
    }

    private static string VietnamTime(DateTimeOffset at) => $"{at.ToOffset(TimeSpan.FromHours(7)):HH:mm dd/MM/yyyy}";

    /// <summary>One day ahead: registrants are reminded of the event.</summary>
    public static OutboxMessage EventReminder(Guid tenant, Guid eventId, string title, DateTimeOffset startsAt, string? place, IReadOnlyList<Guid> accounts, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        var detail = $"Sự kiện bắt đầu lúc {VietnamTime(startsAt)}" + (place is null ? "." : $", tại {place}.");
        return Create(id, new(tenant, eventId, "EVENT", $"{title}: {detail}", "EVENT_REGISTRATION_UPDATED", accounts.ToArray(), 1, id, now, "Nhắc lịch sự kiện"), now);
    }

    /// <summary>One day before the close: voters who have not voted are reminded.</summary>
    public static OutboxMessage VotingReminder(Guid tenant, Guid sessionId, string title, DateTimeOffset closesAt, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(tenant, sessionId, "VOTING_SESSION", $"{title}: Doanh nghiệp chưa bỏ phiếu. Phiên đóng lúc {VietnamTime(closesAt)}.", "VOTING_UPDATED", [], 1, id, now, "Nhắc bỏ phiếu", PendingOnly: true), now);
    }

    /// <summary>One day before the close: companies that have not answered are reminded.</summary>
    public static OutboxMessage SurveyReminder(Guid tenant, Guid surveyId, string title, DateTimeOffset closesAt, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(tenant, surveyId, "SURVEY", $"{title}: Doanh nghiệp chưa trả lời. Khảo sát đóng lúc {VietnamTime(closesAt)}.", "SURVEY_UPDATED", [], 1, id, now, "Nhắc trả lời khảo sát", PendingOnly: true), now);
    }

    /// <summary>The organizer checked the company in by hand: it is told, as it did not scan the code itself.</summary>
    public static OutboxMessage CheckInRevoked(Event e, EventRegistration registration, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(e.TenantId, e.EventId, "EVENT",
            $"{e.Title}: Hiệp hội đã hủy điểm danh thủ công. Đăng ký vẫn còn hiệu lực. Vui lòng điểm danh lại nếu đang tham dự.",
            "EVENT_REGISTRATION_UPDATED", [registration.AccountId], 1, id, now, "Đã hủy điểm danh"), now);
    }

    public static OutboxMessage CheckedIn(Event e, EventRegistration registration, DateTimeOffset at, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(e.TenantId, e.EventId, "EVENT", $"{e.Title}: Hiệp hội đã điểm danh doanh nghiệp lúc {VietnamTime(at)}.", "EVENT_REGISTRATION_UPDATED", [registration.AccountId], 1, id, now, "Đã điểm danh"), now);
    }

    public const string WaitlistClosed = "Sự kiện đã đủ chỗ và đã đóng đăng ký nên bạn chưa thể tham gia. Cảm ơn bạn đã quan tâm.";

    public static OutboxMessage Registration(Event e, EventRegistration registration, DateTimeOffset now, string? reason = null)
    {
        var id = Guid.NewGuid();
        var cancelled = "Sự kiện đã được hủy." + (e.CancellationReason is { } why ? $" Lý do: {why}" : "");
        var detail = reason ?? (e.Status == EventStatus.CANCELLED
            ? e.PaymentRequired && registration.BillingInvoiceId is not null
                ? $"{cancelled} Nếu bạn đã đóng phí, hiệp hội sẽ hoàn phí cho bạn bên ngoài BizConnect và ghi nhận trên hệ thống khi đã hoàn."
                : cancelled
            : registration.Status switch
        {
            EventRegistrationStatus.PENDING_PAYMENT => $"Đã có chỗ; vui lòng thanh toán trước {registration.HoldExpiresAt?.ToOffset(TimeSpan.FromHours(7)):HH:mm dd/MM/yyyy} (giờ Việt Nam).",
            EventRegistrationStatus.CONFIRMED => "Đăng ký tham dự đã được xác nhận.",
            EventRegistrationStatus.CANCELLED => "Đăng ký đã được hủy.",
            _ => "Trạng thái đăng ký đã được cập nhật."
        });
        return Create(id, new(e.TenantId, e.EventId, "EVENT", $"{e.Title}: {detail}", "EVENT_REGISTRATION_UPDATED", [registration.AccountId], 1, id, now), now);
    }

    /// <summary>The organizer moved a published event or changed its place: everyone still registered is told.</summary>
    public static OutboxMessage EventChanged(Event e, IReadOnlyList<Guid> accounts, DateTimeOffset now, bool linkOnly = false)
    {
        var id = Guid.NewGuid();
        var start = e.StartsAt.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm dd/MM/yyyy");
        var detail = linkOnly
            ? "Liên kết họp đã thay đổi. Mở chi tiết sự kiện để tham gia bằng liên kết mới."
            : e.EventFormat == EventFormat.ONLINE
                ? $"Lịch họp trực tuyến đã thay đổi. Bắt đầu lúc {start}. Xem chi tiết sự kiện để cập nhật."
                : $"Thời gian hoặc địa điểm đã thay đổi. Bắt đầu lúc {start} tại {e.VenueName}, {e.AddressText}.";
        return Create(id, new(e.TenantId, e.EventId, "EVENT", $"{e.Title}: {detail}", "EVENT_REGISTRATION_UPDATED", accounts.ToArray(), 1, id, now), now);
    }

    /// <summary>The association recorded or withdrew the refund of a cancelled paid event: tell the registrant.</summary>
    public static OutboxMessage RefundStatement(Event e, EventRegistration registration, string detail, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(e.TenantId, e.EventId, "EVENT", $"{e.Title}: {detail}", "EVENT_REGISTRATION_UPDATED", [registration.AccountId], 1, id, now), now);
    }

    public static OutboxMessage Create(Guid id, CommunityLifecycleNotice notice, DateTimeOffset now) => OutboxMessageRules.CreatePending(new(id, Kind, 1, JsonSerializer.Serialize(notice), now, notice.ObjectType, notice.ObjectId));
}
