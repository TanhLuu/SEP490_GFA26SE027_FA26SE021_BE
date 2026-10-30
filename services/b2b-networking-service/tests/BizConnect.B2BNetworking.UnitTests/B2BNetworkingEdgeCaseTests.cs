using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

// Bổ sung Report 5: nâng độ phủ nhánh ≥80% cho bài giao thương, kết nối, tin nhắn, lịch hẹn và danh mục.
public class B2BNetworkingEdgeCaseTests
{
    private readonly DateTimeOffset _now = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);

    private sealed class Actor : ICurrentActor
    {
        public Guid? AccountId { get; init; } = Guid.NewGuid();
        public string? Role { get; init; } = "BUSINESS_OWNER";
        public string? ScopeType { get; init; } = "COMPANY";
        public Guid? TenantId { get; init; }
        public Guid? CompanyId { get; init; }
        public IReadOnlySet<string> Permissions { get; init; } = new HashSet<string>();
    }

    private BusinessNeed ActiveNeed(DateTimeOffset? expires = null)
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"), [Guid.NewGuid()], _now, expires);
        need.Activate(0, _now);
        return need;
    }

    private (Connection Conn, Guid Requester, Guid Target) Pending()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        return (Connection.Request(a, b, _now), a, b);
    }

    // ---------- FN-035-01 Soạn và sửa bài BUY/SELL ----------

    [Fact(DisplayName = "FN-035-01-TC08: Tiêu đề, mô tả, loại nhu cầu hoặc phạm vi hiệp hội không hợp lệ")]
    public void FN035_01_TC08_BusinessNeedPolicy_Validate_InvalidFields_Throws()
    {
        Guid[] scopes = [Guid.NewGuid()];
        string Code(BusinessNeedDetails d, IReadOnlyCollection<Guid>? s = null) =>
            Assert.Throws<BusinessNeedRuleViolation>(() => BusinessNeedPolicy.Validate(d, s ?? scopes)).Message;

        Assert.Equal("INVALID_BUSINESS_NEED", Code(new(new string('t', 251), "Mo ta", "BUY")));
        Assert.Equal("INVALID_BUSINESS_NEED", Code(new("Tieu de", new string('d', 4001), "BUY")));
        Assert.Equal("INVALID_BUSINESS_NEED", Code(new("Tieu\tde", "Mo ta", "BUY")));
        Assert.Equal("INVALID_BUSINESS_NEED", Code(new("Tieu de", "Mo ta\u0001", "BUY")));
        Assert.Equal("INVALID_BUSINESS_NEED", Code(new("Tieu de", "Mo ta", "RENT")));
        Assert.Equal("INVALID_NEED_SCOPES", Code(new("Tieu de", "Mo ta", "SELL"), [Guid.Empty]));
        Assert.Equal("INVALID_NEED_SCOPES", Code(new("Tieu de", "Mo ta", "SELL"), Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray()));
    }

    [Fact(DisplayName = "FN-035-01-TC09: Phạm vi trùng được gộp và nội dung nhiều dòng hợp lệ")]
    public void FN035_01_TC09_BusinessNeedPolicy_Validate_DuplicateScopesAndMultiline_Normalized()
    {
        var t = Guid.NewGuid();
        var result = BusinessNeedPolicy.Validate(new("Tieu de", "Dong 1\nDong 2\tcot", "SELL"), [t, t]);
        Assert.Equal([t], result);
    }

    [Fact(DisplayName = "FN-035-01-TC10: Quyền sửa bài theo vai trò và doanh nghiệp")]
    public void FN035_01_TC10_BusinessNeedAuthorization_RequireCompanyOwner_Matrix()
    {
        var c1 = Guid.NewGuid();
        RequestFailure Fail(Actor a, Guid company) => Assert.Throws<RequestFailure>(() => BusinessNeedAuthorization.RequireCompanyOwner(a, company));

        Assert.Equal(401, Fail(new Actor { AccountId = null, CompanyId = c1 }, c1).Status);
        Assert.Equal(401, Fail(new Actor { AccountId = Guid.Empty, CompanyId = c1 }, c1).Status);
        Assert.Equal("INVALID_COMPANY", Fail(new Actor { CompanyId = c1 }, Guid.Empty).Code);
        Assert.Equal("BUSINESS_NEED_OWNER_REQUIRED", Fail(new Actor { CompanyId = c1, ScopeType = "TENANT" }, c1).Code);
        Assert.Equal("BUSINESS_NEED_OWNER_REQUIRED", Fail(new Actor { CompanyId = Guid.NewGuid() }, c1).Code);
        var account = Guid.NewGuid();
        Assert.Equal(account, BusinessNeedAuthorization.RequireCompanyOwner(new Actor { AccountId = account, CompanyId = c1 }, c1));
    }

    [Fact(DisplayName = "FN-035-01-TC11: Version âm hoặc lệch khi sửa bài")]
    public void FN035_01_TC11_BusinessNeed_CheckVersion_NegativeOrStale_Throws()
    {
        var need = ActiveNeed();
        Assert.Equal("INVALID_EXPECTED_VERSION", Assert.Throws<BusinessNeedRuleViolation>(() => need.CheckVersion(-1)).Message);
        var stale = Assert.Throws<BusinessNeedRuleViolation>(() => need.CheckVersion(0));
        Assert.True(stale.Conflict);
        need.CheckVersion(1);
    }

    // ---------- FN-035-03 Hạn hiển thị ----------

    [Fact(DisplayName = "FN-035-03-TC05: Không đổi hạn khi bài đã có hạn mặc định đủ 30 ngày")]
    public void FN035_03_TC05_BusinessNeed_ChangeExpiry_NullWhenAlreadyDefault_Throws()
    {
        var need = ActiveNeed();
        var ex = Assert.Throws<BusinessNeedRuleViolation>(() => need.ChangeExpiry(1, null, _now));
        Assert.Equal("NEED_DISPLAY_EXTENSION_NOT_NEEDED", ex.Message);
    }

    [Fact(DisplayName = "FN-035-03-TC06: Gia hạn mặc định cho bài sắp hết và bỏ hạn của bản nháp")]
    public void FN035_03_TC06_BusinessNeed_ChangeExpiry_NullExtendsOrClearsDraft()
    {
        var need = ActiveNeed(_now.AddDays(2));
        need.ChangeExpiry(1, null, _now.AddDays(1));
        Assert.Equal(_now.AddDays(31), need.ExpiresAt);

        var draft = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(), new("Tieu de", "Mo ta", "SELL"), [Guid.NewGuid()], _now, _now.AddDays(10));
        draft.ChangeExpiry(0, null, _now);
        Assert.Null(draft.ExpiresAt);
        Assert.False(BusinessNeedPolicy.IsDisplayEnded(BusinessNeedStatus.DRAFT, _now.AddDays(-1), _now));
        Assert.False(BusinessNeedPolicy.IsDisplayEnded(BusinessNeedStatus.ACTIVE, null, _now));
    }

    // ---------- FN-040-01 / FN-040-02 Lời mời kết nối ----------

    [Fact(DisplayName = "FN-040-01-TC08: Chuyển trạng thái kết nối bởi bên ngoài, sai version hoặc trạng thái không hỗ trợ")]
    public void FN040_01_TC08_Connection_Transition_InvalidActorOrState_Throws()
    {
        var (conn, requester, target) = Pending();

        Assert.Equal("CONNECTION_PARTICIPANT_REQUIRED", Assert.Throws<NetworkingRuleViolation>(() => conn.Transition(Guid.NewGuid(), ConnectionStatus.CONNECTED, 0, _now)).Message);
        Assert.Equal("CONNECTION_VERSION_CONFLICT", Assert.Throws<NetworkingRuleViolation>(() => conn.Transition(target, ConnectionStatus.CONNECTED, -1, _now)).Message);
        Assert.Equal("INVALID_CONNECTION_TRANSITION", Assert.Throws<NetworkingRuleViolation>(() => conn.Transition(target, ConnectionStatus.PENDING, 0, _now)).Message);
        Assert.Equal("INVALID_CONNECTION_TRANSITION", Assert.Throws<NetworkingRuleViolation>(() => conn.Transition(target, "FRIENDS", 0, _now)).Message);
        Assert.Equal("CONNECTION_REQUESTER_REQUIRED", Assert.Throws<NetworkingRuleViolation>(() => conn.Transition(target, ConnectionStatus.CANCELLED, 0, _now)).Message);
        Assert.Equal("CONNECTION_STATE_CONFLICT", Assert.Throws<NetworkingRuleViolation>(() => conn.Transition(requester, ConnectionStatus.CLOSED, 0, _now)).Message);
    }

    [Fact(DisplayName = "FN-040-02-TC04: Rút lời mời, kết thúc kết nối và chặn bằng tên trạng thái")]
    public void FN040_02_TC04_Connection_Transition_CancelCloseBlock_Valid()
    {
        var (cancelled, requester, _) = Pending();
        cancelled.Transition(requester, "CANCELLED", 0, _now);
        Assert.Equal(ConnectionStatus.CANCELLED, cancelled.Status);
        Assert.NotNull(cancelled.ClosedAt);

        var (conn, a, b) = Pending();
        conn.Transition(b, ConnectionStatus.CONNECTED, 0, _now);
        Assert.Equal(_now, conn.ConnectedAt);
        conn.RequireReusable();
        Assert.Equal("CONNECTION_STATE_CONFLICT", Assert.Throws<NetworkingRuleViolation>(() => conn.Transition(b, ConnectionStatus.DECLINED, 1, _now)).Message);
        conn.Transition(a, ConnectionStatus.CLOSED, 1, _now.AddDays(1));
        Assert.Equal(ConnectionStatus.CLOSED, conn.Status);
        Assert.Equal("CONNECTION_STATE_CONFLICT", Assert.Throws<NetworkingRuleViolation>(() => conn.Transition(a, ConnectionStatus.BLOCKED, 2, _now)).Message);
        Assert.Throws<NetworkingRuleViolation>(() => conn.RequireReusable());
    }

    // ---------- FN-040-03 / FN-040-04 ----------

    [Fact(DisplayName = "FN-040-03-TC04: Gửi lại khi còn PENDING hoặc bởi doanh nghiệp ngoài")]
    public void FN040_03_TC04_Connection_RequestAgain_InvalidState_Throws()
    {
        var (conn, requester, target) = Pending();
        Assert.Equal("CONNECTION_REOPEN_POLICY_REQUIRED", Assert.Throws<NetworkingRuleViolation>(() => conn.RequestAgain(requester, _now.AddDays(30), TimeSpan.FromDays(7))).Message);
        Assert.Equal("CONNECTION_PARTICIPANT_REQUIRED", Assert.Throws<NetworkingRuleViolation>(() => conn.RequestAgain(Guid.NewGuid(), _now, TimeSpan.Zero)).Message);
        conn.Transition(requester, ConnectionStatus.CANCELLED, 0, _now);
        conn.RequestAgain(requester, _now.AddDays(7), TimeSpan.FromDays(7));
        Assert.Equal(ConnectionStatus.PENDING, conn.Status);
    }

    [Fact(DisplayName = "FN-040-04-TC08: Bỏ chặn bởi doanh nghiệp ngoài hoặc sai version")]
    public void FN040_04_TC08_Connection_Unblock_OutsiderOrStale_Throws()
    {
        var (conn, a, b) = Pending();
        conn.Transition(a, ConnectionStatus.BLOCKED, 0, _now);
        Assert.Equal("CONNECTION_PARTICIPANT_REQUIRED", Assert.Throws<NetworkingRuleViolation>(() => conn.Unblock(Guid.NewGuid(), 1, _now)).Message);
        Assert.Equal("CONNECTION_VERSION_CONFLICT", Assert.Throws<NetworkingRuleViolation>(() => conn.Unblock(a, 0, _now)).Message);
        Assert.Throws<NetworkingRuleViolation>(() => conn.RequireReusable());
    }

    // ---------- FN-039-01 Lời giới thiệu ----------

    [Fact(DisplayName = "FN-039-01-TC05: Loại người giới thiệu lạ, thiếu người giới thiệu hoặc bài liên quan rỗng")]
    public void FN039_01_TC05_BusinessIntroduction_Send_InvalidIntroducer_Throws()
    {
        string Code(string type, Guid introducer, Guid? need) => Assert.Throws<NetworkingRuleViolation>(() =>
            BusinessIntroduction.Send(type, introducer, Guid.NewGuid(), Guid.NewGuid(), need, null, _now)).Message;

        Assert.Equal("INVALID_INTRODUCTION", Code("ASSOCIATION", Guid.NewGuid(), null));
        Assert.Equal("INVALID_INTRODUCTION", Code("BUSINESS", Guid.Empty, null));
        Assert.Equal("INVALID_INTRODUCTION", Code("BUSINESS", Guid.NewGuid(), Guid.Empty));
        var need = Guid.NewGuid();
        Assert.Equal(need, BusinessIntroduction.Send("BUSINESS", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), need, "   ", _now).BusinessNeedId);
    }

    // ---------- FN-041-02 Gửi tin nhắn ----------

    [Fact(DisplayName = "FN-041-02-TC07: Tin nhắn tệp, loại lạ, ký tự điều khiển hoặc thiếu định danh")]
    public void FN041_02_TC07_Message_Send_Variants()
    {
        var conv = Guid.NewGuid(); var acc = Guid.NewGuid(); var com = Guid.NewGuid();
        Assert.Equal(MessageType.FILE, Message.Send(conv, acc, com, "FILE", null, 2, 4000, _now).MessageType);
        Assert.Equal("Xin chao\nban", Message.Send(conv, acc, com, "TEXT", "Xin chao\nban", 0, 4000, _now).Content);

        foreach (var send in new Action[]
        {
            () => Message.Send(conv, acc, com, "FILE", null, 0, 4000, _now),
            () => Message.Send(conv, acc, com, "TEXT", "Kem tep", 1, 4000, _now),
            () => Message.Send(conv, acc, com, "VOICE", "x", 0, 4000, _now),
            () => Message.Send(conv, acc, com, "TEXT", "Chuong\u0007", 0, 4000, _now),
            () => Message.Send(conv, acc, com, "TEXT", "x", 0, 0, _now),
            () => Message.Send(Guid.Empty, acc, com, "TEXT", "x", 0, 4000, _now),
        })
            Assert.Equal("INVALID_MESSAGE", Assert.Throws<MessagingRuleViolation>(send).Message);

        MessagingPolicy.RequireLive(ConversationStatus.ACTIVE, ConnectionStatus.CONNECTED);
        Assert.False(MessagingPolicy.IsUnread(com, com, null));
    }

    // ---------- FN-042-02 / FN-042-03 Lịch hẹn ----------

    private (Meeting Meeting, MeetingParticipant A, MeetingParticipant B, CompanyPair Pair, Guid AccA, Guid AccB) MeetingFixture()
    {
        var ca = Guid.NewGuid(); var cb = Guid.NewGuid(); var accA = Guid.NewGuid(); var accB = Guid.NewGuid();
        var meeting = Meeting.Create(Guid.NewGuid(), accA, "Gap mat", null, "ONLINE", null, "https://meet.com/x", _now.AddDays(1), _now.AddDays(1).AddHours(1), _now);
        var pa = MeetingParticipant.Invite(meeting.MeetingId, ca, accA, _now);
        var pb = MeetingParticipant.Invite(meeting.MeetingId, cb, accB);
        return (meeting, pa, pb, CompanyPair.Create(ca, cb), accA, accB);
    }

    [Fact(DisplayName = "FN-042-02-TC04: Chưa đủ hai bên nhận lời, phản hồi lặp lại và đổi lịch không phải người tham gia")]
    public void FN042_02_TC04_Meeting_ConfirmRespondReschedule_Guards()
    {
        var (m, a, b, pair, accA, accB) = MeetingFixture();

        Assert.False(m.ConfirmIfReady([a, b], pair));
        b.Respond(accB, false, _now);
        Assert.Equal(MeetingResponseStatus.DECLINED, b.ResponseStatus);
        Assert.Equal("MEETING_RESPONSE_CONFLICT", Assert.Throws<MeetingRuleViolation>(() => b.Respond(accB, true, _now)).Message);
        Assert.False(m.ConfirmIfReady([a, b], pair));
        Assert.Equal("MEETING_OWN_PARTICIPANT_REQUIRED", Assert.Throws<MeetingRuleViolation>(() =>
            m.Reschedule(Guid.NewGuid(), 0, _now.AddDays(2), _now.AddDays(2).AddHours(1), _now, [a, b])).Message);
        Assert.Equal("INVALID_MEETING_PARTICIPANT", Assert.Throws<MeetingRuleViolation>(() => MeetingParticipant.Invite(m.MeetingId, Guid.Empty, accA)).Message);
    }

    [Fact(DisplayName = "FN-042-02-TC05: Xác nhận khi cả hai bên nhận lời và không xác nhận lại")]
    public void FN042_02_TC05_Meeting_ConfirmIfReady_BothAccepted_Confirmed()
    {
        var (m, a, b, pair, accA, accB) = MeetingFixture();
        b.Respond(accB, true, _now);

        Assert.True(m.ConfirmIfReady([a, b], pair));
        Assert.Equal(MeetingStatus.CONFIRMED, m.Status);
        Assert.False(m.ConfirmIfReady([a, b], pair));
    }

    [Fact(DisplayName = "FN-042-03-TC03: Hoàn tất cuộc gặp đã xác nhận, sai version hoặc đã kết thúc")]
    public void FN042_03_TC03_Meeting_Complete_ConfirmedAndTerminal()
    {
        var (m, a, b, pair, accA, accB) = MeetingFixture();
        b.Respond(accB, true, _now);
        m.ConfirmIfReady([a, b], pair);

        Assert.Equal("MEETING_VERSION_CONFLICT", Assert.Throws<MeetingRuleViolation>(() => m.Complete(0, _now.AddDays(1))).Message);
        Assert.Equal("MEETING_COMPLETION_NOT_ALLOWED", Assert.Throws<MeetingRuleViolation>(() => m.Complete(1, _now)).Message);
        m.Complete(1, m.StartsAt);
        Assert.Equal(MeetingStatus.COMPLETED, m.Status);
        Assert.Equal("MEETING_TERMINAL", Assert.Throws<MeetingRuleViolation>(() => m.Cancel(2)).Message);
        Assert.Equal("MEETING_NOT_EXPIRED", Assert.Throws<MeetingRuleViolation>(() => m.ExpireProposal(_now.AddDays(3))).Message);
    }

    // ---------- FN-034-01 Danh mục sản phẩm/dịch vụ ----------

    [Fact(DisplayName = "FN-034-01-TC07: Danh mục thiếu doanh nghiệp, giá lẻ 3 số thập phân hoặc trạng thái lạ")]
    public void FN034_01_TC07_CompanyCatalogItem_InvalidInput_Throws()
    {
        Assert.Equal("INVALID_COMPANY", Assert.Throws<BusinessNeedRuleViolation>(() => CompanyCatalogItem.Create(Guid.Empty, "PRODUCT", "Ten", null, 1, null, _now)).Message);
        Assert.Equal("INVALID_CATALOG_ITEM", Assert.Throws<BusinessNeedRuleViolation>(() => CompanyCatalogItem.Create(Guid.NewGuid(), "PRODUCT", "Ten", null, 1.005m, null, _now)).Message);
        Assert.Equal("INVALID_CATALOG_ITEM", Assert.Throws<BusinessNeedRuleViolation>(() => CompanyCatalogItem.Create(Guid.NewGuid(), "PRODUCT", "Ten", "Mo ta\u0001", 1, null, _now)).Message);
        Assert.Equal("INVALID_CATALOG_ITEM", Assert.Throws<BusinessNeedRuleViolation>(() => CompanyCatalogItem.Create(Guid.NewGuid(), "PRODUCT", "Ten", null, 1, Guid.Empty, _now)).Message);
        var item = CompanyCatalogItem.Create(Guid.NewGuid(), "SERVICE", " Tu van ", "  ", null, null, _now);
        Assert.Null(item.Description);
        Assert.Equal("INVALID_CATALOG_STATUS", Assert.Throws<BusinessNeedRuleViolation>(() => item.Update("SERVICE", "Tu van", null, null, null, "DELETED", item.Version, _now)).Message);
    }
}
