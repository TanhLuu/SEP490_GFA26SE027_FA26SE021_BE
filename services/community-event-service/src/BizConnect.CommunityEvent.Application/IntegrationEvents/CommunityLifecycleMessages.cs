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
    public static OutboxMessage Voting(VotingSession session, bool published, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(session.TenantId, session.VotingSessionId, "VOTING_SESSION", session.Title, published ? "VOTING_RESULTS_PUBLISHED" : "VOTING_OPENED", [], 1, id, published || session.OpensAt < now ? now : session.OpensAt), now);
    }

    public static OutboxMessage Registration(Event e, EventRegistration registration, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        var detail = e.Status == EventStatus.CANCELLED
            ? e.PaymentRequired && registration.BillingInvoiceId is not null
                ? "Sự kiện đã được hủy. Nếu bạn đã đóng phí, hiệp hội sẽ hoàn phí cho bạn bên ngoài BizConnect và ghi nhận trên hệ thống khi đã hoàn."
                : "Sự kiện đã được hủy."
            : registration.Status switch
        {
            EventRegistrationStatus.PENDING_PAYMENT => $"Đã có chỗ; vui lòng thanh toán trước {registration.HoldExpiresAt?.ToOffset(TimeSpan.FromHours(7)):HH:mm dd/MM/yyyy} (giờ Việt Nam).",
            EventRegistrationStatus.CONFIRMED => "Đăng ký tham dự đã được xác nhận.",
            EventRegistrationStatus.CANCELLED => "Đăng ký đã được hủy.",
            _ => "Trạng thái đăng ký đã được cập nhật."
        };
        return Create(id, new(e.TenantId, e.EventId, "EVENT", $"{e.Title}: {detail}", "EVENT_REGISTRATION_UPDATED", [registration.AccountId], 1, id, now), now);
    }

    /// <summary>The association recorded or withdrew the refund of a cancelled paid event: tell the registrant.</summary>
    public static OutboxMessage RefundStatement(Event e, EventRegistration registration, string detail, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(e.TenantId, e.EventId, "EVENT", $"{e.Title}: {detail}", "EVENT_REGISTRATION_UPDATED", [registration.AccountId], 1, id, now), now);
    }

    public static OutboxMessage Create(Guid id, CommunityLifecycleNotice notice, DateTimeOffset now) => OutboxMessageRules.CreatePending(new(id, Kind, 1, JsonSerializer.Serialize(notice), now, notice.ObjectType, notice.ObjectId));
}
