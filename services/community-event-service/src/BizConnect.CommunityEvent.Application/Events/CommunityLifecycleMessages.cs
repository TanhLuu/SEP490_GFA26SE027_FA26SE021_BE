using BizConnect.CommunityEvent.Domain;
using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Voting;
using BizConnect.CommunityEvent.Domain.Integration;

namespace BizConnect.CommunityEvent.Application.Events;

public sealed record CommunityLifecycleNotice(Guid TenantId, Guid ObjectId, string ObjectType, string Title,
    string TopicCode, Guid[] AccountIds, int Page, Guid OriginalEventId, DateTimeOffset NotBefore);

public static class CommunityLifecycleMessages
{
    public const string Kind = "CommunityLifecycleNotice";
    public static OutboxMessage Voting(VotingSession session, bool published, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        return Create(id, new(session.TenantId, session.VotingSessionId, "VOTING_SESSION", session.Title,
            published ? "VOTING_RESULTS_PUBLISHED" : "VOTING_OPENED", [], 1, id,
            published || session.OpensAt < now ? now : session.OpensAt), now);
    }
    public static OutboxMessage Registration(Event e, EventRegistration registration, DateTimeOffset now)
    {
        var id = Guid.NewGuid();
        var detail = e.Status == EventStatus.CANCELLED ? "Sự kiện đã được hủy." : registration.Status switch
        {
            EventRegistrationStatus.PENDING_PAYMENT => $"Đã có chỗ; vui lòng thanh toán trước {registration.HoldExpiresAt?.ToOffset(TimeSpan.FromHours(7)):HH:mm dd/MM/yyyy} (giờ Việt Nam).",
            EventRegistrationStatus.CONFIRMED => "Đăng ký tham dự đã được xác nhận.",
            EventRegistrationStatus.CANCELLED => "Đăng ký đã được hủy.",
            _ => "Trạng thái đăng ký đã được cập nhật."
        };
        return Create(id, new(e.TenantId, e.EventId, "EVENT", $"{e.Title}: {detail}", "EVENT_REGISTRATION_UPDATED",
            [registration.AccountId], 1, id, now), now);
    }
    public static OutboxMessage Create(Guid id, CommunityLifecycleNotice notice, DateTimeOffset now) =>
        OutboxMessage.CreatePending(new(id, Kind, 1, JsonSerializer.Serialize(notice), now, notice.ObjectType, notice.ObjectId));
}
