using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Domain;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public class B2BNetworkingDomainTests
{
    private readonly DateTimeOffset _now = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);

    private sealed class FakeActor : ICurrentActor
    {
        public Guid? AccountId { get; set; } = Guid.NewGuid();
        public string? Role { get; set; } = "BUSINESS_OWNER";
        public string? ScopeType { get; set; } = "COMPANY";
        public Guid? CompanyId { get; set; }
        public Guid? TenantId { get; set; }
        public IReadOnlySet<string> Permissions { get; set; } = new HashSet<string>();
        public bool IsSuperAdmin => Role == "SUPER_ADMIN";
    }

    // --- FN-035 BusinessNeed ---
    [Fact(DisplayName = "FN-035-02-TC01: Bài nháp hợp lệ được công bố")]
    public void FN035_02_TC01_BusinessNeed_Activate_DraftToActive_Success()
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de hop le", "Mo ta chi tiet nhu cau", "BUY"),
            [Guid.NewGuid()], _now, _now.AddDays(30));

        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);

        need.Activate(0, _now);

        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
        Assert.NotNull(need.PublishedAt);
    }

    [Fact(DisplayName = "FN-035-01-TC01: Phạm vi hiệp hội rỗng")]
    public void FN035_01_TC01_BusinessNeedPolicy_Validate_EmptyScopes_ThrowsException()
    {
        var details = new BusinessNeedDetails("Tieu de", "Mo ta", "BUY");
        var ex = Assert.Throws<BusinessNeedRuleViolation>(() =>
            BusinessNeedPolicy.Validate(details, Array.Empty<Guid>()));
        Assert.Equal("INVALID_NEED_SCOPES", ex.Message);
    }

    [Fact(DisplayName = "FN-035-02-TC02: Không chọn hạn khi công bố")]
    public void FN035_02_TC02_BusinessNeed_Activate_DefaultExpiry30Days()
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"),
            [Guid.NewGuid()], _now, expiresAt: null);

        need.Activate(0, _now);

        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
        Assert.Equal(_now.AddDays(30), need.ExpiresAt);
    }

    [Fact(DisplayName = "FN-035-02-TC03: Tạm ẩn bài ACTIVE đúng version")]
    public void FN035_02_TC03_BusinessNeed_Pause_ActiveToPaused_KeepsExpiry()
    {
        var expiresAt = _now.AddDays(10);
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"),
            [Guid.NewGuid()], _now, expiresAt);
        need.Activate(0, _now);

        need.Pause(1, _now);

        Assert.Equal(BusinessNeedStatus.PAUSED, need.Status);
        Assert.Equal(expiresAt, need.ExpiresAt);
    }

    [Fact(DisplayName = "FN-035-02-TC04: Mở lại bài PAUSED còn hạn")]
    public void FN035_02_TC04_BusinessNeed_Activate_PausedToActive_PreservesExpiry()
    {
        var expiresAt = _now.AddDays(10);
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"),
            [Guid.NewGuid()], _now, expiresAt);
        need.Activate(0, _now);
        need.Pause(1, _now);

        need.Activate(2, _now);

        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
        Assert.Equal(expiresAt, need.ExpiresAt);
    }

    [Fact(DisplayName = "FN-035-03-TC01: Thời điểm hiển thị chạm ExpiresAt")]
    public void FN035_03_TC01_BusinessNeedPolicy_IsDisplayEnded_ExactBoundary_ReturnsTrue()
    {
        var expiresAt = _now;
        var isEnded = BusinessNeedPolicy.IsDisplayEnded(BusinessNeedStatus.ACTIVE, expiresAt, _now);
        Assert.True(isEnded);

        var isNotEnded = BusinessNeedPolicy.IsDisplayEnded(BusinessNeedStatus.ACTIVE, _now.AddMinutes(5), _now);
        Assert.False(isNotEnded);
    }

    [Fact(DisplayName = "FN-035-03-TC02: Gia hạn hiển thị sau khi đã hết hạn")]
    public void FN035_03_TC02_BusinessNeed_ChangeExpiry_WhenExpired_ThrowsException()
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"),
            [Guid.NewGuid()], _now.AddDays(-31), _now.AddDays(-1));
        need.Activate(0, _now.AddDays(-31));

        var ex = Assert.Throws<BusinessNeedRuleViolation>(() =>
            need.ChangeExpiry(1, _now.AddDays(30), _now));
        Assert.Equal("NEED_DISPLAY_ENDED", ex.Message);
    }

    [Fact(DisplayName = "FN-035-01-TC02: Sửa bài sai version hoặc version đã cạn")]
    public void FN035_01_TC02_BusinessNeed_CheckVersion_Mismatched_ThrowsException()
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"),
            [Guid.NewGuid()], _now);

        var ex = Assert.Throws<BusinessNeedRuleViolation>(() => need.CheckVersion(99));
        Assert.Equal("NEED_VERSION_CONFLICT", ex.Message);
    }

    [Fact(DisplayName = "FN-035-02-TC05: Chủ đóng bài")]
    public void FN035_02_TC05_BusinessNeed_Close_ActiveToClosed_Success()
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"),
            [Guid.NewGuid()], _now);
        need.Activate(0, _now);

        need.Close(1, _now);

        Assert.Equal(BusinessNeedStatus.CLOSED, need.Status);
    }

    [Fact(DisplayName = "FN-035-01-TC03: Tạo bài không có hiệp hội đủ điều kiện hoặc đơn vị sai")]
    public void FN035_01_TC03_BusinessNeed_EmptyScopesOrInvalidUnit_ThrowsException()
    {
        var ex = Assert.Throws<BusinessNeedRuleViolation>(() =>
            BusinessNeedPolicy.Validate(new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"), []));
        Assert.Equal("INVALID_NEED_SCOPES", ex.Message);
    }

    [Fact(DisplayName = "FN-035-01-TC04: SA không được dùng quyền Business của C1")]
    public void FN035_01_TC04_BusinessNeedAuthorization_SuperAdminCannotActAsCompanyOwner()
    {
        var c1 = Guid.NewGuid();
        var saActor = new FakeActor
        {
            Role = "SUPER_ADMIN",
            ScopeType = "PLATFORM",
            CompanyId = null
        };

        var ex = Assert.Throws<RequestFailure>(() =>
            BusinessNeedAuthorization.RequireCompanyOwner(saActor, c1));
        Assert.Equal(403, ex.Status);
        Assert.Equal("BUSINESS_NEED_OWNER_REQUIRED", ex.Code);
    }

    [Fact(DisplayName = "FN-035-01-TC05: Business đúng authority C1")]
    public void FN035_01_TC05_BusinessNeedAuthorization_ValidCompanyOwner_Success()
    {
        var c1 = Guid.NewGuid();
        var boActor = new FakeActor
        {
            Role = "BUSINESS_OWNER",
            ScopeType = "COMPANY",
            CompanyId = c1
        };

        var accountId = BusinessNeedAuthorization.RequireCompanyOwner(boActor, c1);
        Assert.Equal(boActor.AccountId, accountId);
    }

    // --- FN-034 CompanyCatalogItem ---
    [Fact(DisplayName = "FN-034-01-TC01: Tạo catalog PRODUCT hợp lệ")]
    public void FN034_01_TC01_CompanyCatalogItem_CreateProduct_Success()
    {
        var companyId = Guid.NewGuid();
        var item = CompanyCatalogItem.Create(companyId, "PRODUCT", "San pham A", "Mo ta A", 1000m, null, _now);

        Assert.Equal(CatalogItemKind.PRODUCT, item.Kind);
        Assert.Equal("San pham A", item.Name);
        Assert.Equal(1000m, item.Price);
        Assert.Equal(CatalogItemStatus.ACTIVE, item.Status);
    }

    [Fact(DisplayName = "FN-034-01-TC02: Tạo catalog SERVICE hợp lệ")]
    public void FN034_01_TC02_CompanyCatalogItem_CreateService_Success()
    {
        var companyId = Guid.NewGuid();
        var item = CompanyCatalogItem.Create(companyId, "SERVICE", "Dich vu B", "Mo ta B", 2500m, null, _now);

        Assert.Equal(CatalogItemKind.SERVICE, item.Kind);
        Assert.Equal("Dich vu B", item.Name);
        Assert.Equal(2500m, item.Price);
    }

    [Fact(DisplayName = "FN-034-01-TC03: Giá catalog âm")]
    public void FN034_01_TC03_CompanyCatalogItem_Create_NegativePrice_ThrowsException()
    {
        var companyId = Guid.NewGuid();
        var ex = Assert.Throws<BusinessNeedRuleViolation>(() =>
            CompanyCatalogItem.Create(companyId, "PRODUCT", "San pham", null, -1m, null, _now));
        Assert.Equal("INVALID_CATALOG_ITEM", ex.Message);
    }

    [Fact(DisplayName = "FN-034-01-TC04: Chuyển ACTIVE sang HIDDEN")]
    public void FN034_01_TC04_CompanyCatalogItem_Update_StatusToHidden_Success()
    {
        var companyId = Guid.NewGuid();
        var item = CompanyCatalogItem.Create(companyId, "PRODUCT", "San pham", null, 1000m, null, _now);

        item.Update("PRODUCT", "San pham", null, 1000m, null, "HIDDEN", 1, _now);

        Assert.Equal(CatalogItemStatus.HIDDEN, item.Status);
        Assert.Equal(2, item.Version);
    }

    [Fact(DisplayName = "FN-034-01-TC05: Sửa bằng version cũ")]
    public void FN034_01_TC05_CompanyCatalogItem_Update_StaleVersion_ThrowsException()
    {
        var companyId = Guid.NewGuid();
        var item = CompanyCatalogItem.Create(companyId, "PRODUCT", "San pham", null, 1000m, null, _now);

        var ex = Assert.Throws<BusinessNeedRuleViolation>(() =>
            item.Update("PRODUCT", "San pham", null, 1000m, null, "HIDDEN", 99, _now));
        Assert.Equal("CATALOG_VERSION_CONFLICT", ex.Message);
    }

    // --- FN-040 CompanyPair & Connection ---
    [Fact(DisplayName = "FN-040-01-TC01: Kết nối doanh nghiệp với chính nó")]
    public void FN040_01_TC01_CompanyPair_SameCompany_ThrowsException()
    {
        var companyId = Guid.NewGuid();
        var ex = Assert.Throws<NetworkingRuleViolation>(() => CompanyPair.Create(companyId, companyId));
        Assert.Equal("INVALID_CONNECTION_PAIR", ex.Message);
    }

    [Fact(DisplayName = "FN-040-01-TC02: Đảo thứ tự hai doanh nghiệp")]
    public void FN040_01_TC02_CompanyPair_DirectionIndependence_ProducesSameKey()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();

        var pair1 = CompanyPair.Create(c1, c2);
        var pair2 = CompanyPair.Create(c2, c1);

        Assert.Equal(pair1, pair2);
        Assert.True(pair1.Contains(c1));
        Assert.True(pair1.Contains(c2));
    }

    [Fact(DisplayName = "FN-040-01-TC03: Người gửi rút lời mời đang chờ")]
    public void FN040_01_TC03_Connection_Cancel_RequesterCancelsPending_Success()
    {
        var requester = Guid.NewGuid();
        var target = Guid.NewGuid();
        var conn = Connection.Request(requester, target, _now);

        conn.Transition(requester, ConnectionStatus.CANCELLED, 0, _now);

        Assert.Equal(ConnectionStatus.CANCELLED, conn.Status);
    }

    [Fact(DisplayName = "FN-040-02-TC01: Người nhận chấp nhận kết nối PENDING")]
    public void FN040_02_TC01_Connection_Transition_RecipientAccepts_Connected()
    {
        var requester = Guid.NewGuid();
        var target = Guid.NewGuid();
        var conn = Connection.Request(requester, target, _now);

        conn.Transition(target, ConnectionStatus.CONNECTED, 0, _now);

        Assert.Equal(ConnectionStatus.CONNECTED, conn.Status);
        Assert.NotNull(conn.ConnectedAt);
    }

    [Fact(DisplayName = "FN-040-02-TC02: Người gửi tự chấp nhận lời mời của mình")]
    public void FN040_02_TC02_Connection_Transition_RequesterCannotAccept_ThrowsException()
    {
        var requester = Guid.NewGuid();
        var target = Guid.NewGuid();
        var conn = Connection.Request(requester, target, _now);

        var ex = Assert.Throws<NetworkingRuleViolation>(() =>
            conn.Transition(requester, ConnectionStatus.CONNECTED, 0, _now));
        Assert.Equal("CONNECTION_RECIPIENT_REQUIRED", ex.Message);
    }

    [Fact(DisplayName = "FN-040-02-TC03: Đổi kết nối sai version")]
    public void FN040_02_TC03_Connection_Transition_MismatchedVersion_ThrowsConflict()
    {
        var requester = Guid.NewGuid();
        var target = Guid.NewGuid();
        var conn = Connection.Request(requester, target, _now);

        var ex = Assert.Throws<NetworkingRuleViolation>(() =>
            conn.Transition(target, ConnectionStatus.CONNECTED, 99, _now));
        Assert.Equal("CONNECTION_VERSION_CONFLICT", ex.Message);
        Assert.True(ex.Conflict);
    }

    [Fact(DisplayName = "FN-040-03-TC01: Gửi lại trước/đúng hạn cooldown")]
    public void FN040_03_TC01_Connection_RequestAgain_DuringCooldown_ThrowsException()
    {
        var requester = Guid.NewGuid();
        var target = Guid.NewGuid();
        var conn = Connection.Request(requester, target, _now);
        conn.Transition(target, ConnectionStatus.DECLINED, 0, _now);

        var cooldown = TimeSpan.FromDays(7);
        var ex = Assert.Throws<NetworkingRuleViolation>(() =>
            conn.RequestAgain(requester, _now.AddDays(3), cooldown));
        Assert.Equal("CONNECTION_RETRY_COOLDOWN", ex.Message);
    }

    [Fact(DisplayName = "FN-040-04-TC01: Bên bị chặn tự bỏ chặn")]
    public void FN040_04_TC01_Connection_Unblock_BlockedPartyCannotUnblock_ThrowsException()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var conn = Connection.Request(c1, c2, _now);
        conn.Transition(c1, ConnectionStatus.BLOCKED, 0, _now);

        var ex = Assert.Throws<NetworkingRuleViolation>(() =>
            conn.Unblock(c2, 1, _now));
        Assert.Equal("CONNECTION_BLOCKER_REQUIRED", ex.Message);
    }

    [Fact(DisplayName = "FN-040-04-TC02: Bên bị chặn tự bỏ chặn bị từ chối")]
    public void FN040_04_TC02_Connection_Unblock_OnlyBlockerCanUnblock()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var conn = Connection.Request(c1, c2, _now);
        conn.Transition(c1, ConnectionStatus.BLOCKED, 0, _now);

        // c2 cố bỏ chặn -> lỗi
        var ex = Assert.Throws<NetworkingRuleViolation>(() => conn.Unblock(c2, 1, _now));
        Assert.Equal("CONNECTION_BLOCKER_REQUIRED", ex.Message);

        // c1 (blocker) bỏ chặn -> thành công
        conn.Unblock(c1, 1, _now);
        Assert.Equal(ConnectionStatus.CLOSED, conn.Status);
    }

    // --- FN-039 BusinessIntroduction ---
    [Fact(DisplayName = "FN-039-02-TC01: Người nhận chấp nhận lời giới thiệu")]
    public void FN039_02_TC01_BusinessIntroduction_Respond_RecipientAccepts_Success()
    {
        var from = Guid.NewGuid();
        var to = Guid.NewGuid();
        var intro = BusinessIntroduction.Send("BUSINESS", Guid.NewGuid(), from, to, null, "Loi gioi thieu", _now);

        intro.Respond(to, accept: true);

        Assert.Equal(IntroductionStatus.ACCEPTED, intro.Status);
    }

    [Fact(DisplayName = "FN-039-02-TC02: Người không phải bên nhận phản hồi giới thiệu")]
    public void FN039_02_TC02_BusinessIntroduction_Respond_NonRecipient_ThrowsException()
    {
        var from = Guid.NewGuid();
        var to = Guid.NewGuid();
        var other = Guid.NewGuid();
        var intro = BusinessIntroduction.Send("BUSINESS", Guid.NewGuid(), from, to, null, "Loi gioi thieu", _now);

        var ex = Assert.Throws<NetworkingRuleViolation>(() => intro.Respond(other, accept: true));
        Assert.Equal("INTRODUCTION_RECIPIENT_REQUIRED", ex.Message);
    }

    [Fact(DisplayName = "FN-039-02-TC03: Phản hồi lại giới thiệu đã nhận/từ chối")]
    public void FN039_02_TC03_BusinessIntroduction_Respond_AlreadyResponded_ThrowsConflict()
    {
        var from = Guid.NewGuid();
        var to = Guid.NewGuid();
        var intro = BusinessIntroduction.Send("BUSINESS", Guid.NewGuid(), from, to, null, "Loi gioi thieu", _now);
        intro.Respond(to, accept: true);

        var ex = Assert.Throws<NetworkingRuleViolation>(() => intro.Respond(to, accept: false));
        Assert.Equal("INTRODUCTION_STATE_CONFLICT", ex.Message);
        Assert.True(ex.Conflict);
    }

    // --- FN-041 Messaging ---
    [Fact(DisplayName = "FN-041-02-TC01: Gửi tin khi quan hệ không CONNECTED")]
    public void FN041_02_TC01_MessagingPolicy_RequireLive_NonConnected_ThrowsException()
    {
        var ex = Assert.Throws<MessagingRuleViolation>(() =>
            MessagingPolicy.RequireLive(ConversationStatus.ACTIVE, ConnectionStatus.PENDING));
        Assert.Equal("MESSAGING_RELATIONSHIP_NOT_ACTIVE", ex.Message);
    }

    [Fact(DisplayName = "FN-041-02-TC02: Gửi nội dung hợp lệ")]
    public void FN041_02_TC02_Message_Send_ValidContent_Success()
    {
        var msg = Message.Send(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "TEXT", "Xin chao!", 0, 4000, _now);
        Assert.Equal("Xin chao!", msg.Content);
        Assert.Equal(MessageType.TEXT, msg.MessageType);
    }

    [Fact(DisplayName = "FN-041-02-TC03: Tin nhắn rỗng hoặc vượt giới hạn")]
    public void FN041_02_TC03_Message_Send_EmptyOrOverLimit_ThrowsException()
    {
        var exEmpty = Assert.Throws<MessagingRuleViolation>(() =>
            Message.Send(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "TEXT", "   ", 0, 4000, _now));
        Assert.Equal("INVALID_MESSAGE", exEmpty.Message);

        var exLong = Assert.Throws<MessagingRuleViolation>(() =>
            Message.Send(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "TEXT", new string('A', 4001), 0, 4000, _now));
        Assert.Equal("INVALID_MESSAGE", exLong.Message);
    }

    [Fact(DisplayName = "FN-041-01-TC01: Company không phải bên tham gia mở conversation")]
    public void FN041_01_TC01_Conversation_Open_NonParticipantCompany_ThrowsException()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var c3 = Guid.NewGuid();
        var conn = Connection.Request(c1, c2, _now);
        conn.Transition(c2, ConnectionStatus.CONNECTED, 0, _now);

        var ex = Assert.Throws<MessagingRuleViolation>(() =>
            Conversation.Open(conn, c3, _now));
        Assert.Equal("CONVERSATION_PARTICIPANT_REQUIRED", ex.Message);
    }

    [Fact(DisplayName = "FN-041-03-TC01: Đọc lại receipt đã ghi")]
    public void FN041_03_TC01_MessageReceipt_Acknowledge_AlreadyRead_Idempotent()
    {
        var receipt = MessageReceipt.Create(Guid.NewGuid(), Guid.NewGuid());
        receipt.Acknowledge(read: true, _now);
        var firstReadAt = receipt.ReadAt;

        receipt.Acknowledge(read: true, _now.AddMinutes(5));
        Assert.Equal(firstReadAt, receipt.ReadAt); // Không ghi đè timestamp đọc lần đầu
    }

    [Fact(DisplayName = "FN-041-02-TC04: Kết nối bị chặn/đóng")]
    public void FN041_02_TC04_MessagingPolicy_RequireLive_ClosedOrBlocked_ThrowsException()
    {
        var exClosed = Assert.Throws<MessagingRuleViolation>(() =>
            MessagingPolicy.RequireLive(ConversationStatus.CLOSED, ConnectionStatus.CONNECTED));
        Assert.Equal("MESSAGING_RELATIONSHIP_NOT_ACTIVE", exClosed.Message);

        var exBlocked = Assert.Throws<MessagingRuleViolation>(() =>
            MessagingPolicy.RequireLive(ConversationStatus.ACTIVE, ConnectionStatus.BLOCKED));
        Assert.Equal("MESSAGING_RELATIONSHIP_NOT_ACTIVE", exBlocked.Message);
    }

    // --- FN-042 Meetings ---
    [Fact(DisplayName = "FN-042-01-TC01: Lịch hẹn kết thúc trước bắt đầu")]
    public void FN042_01_TC01_MeetingRules_Schedule_StartAfterEnd_ThrowsException()
    {
        var start = _now.AddHours(2);
        var end = _now.AddHours(1);

        var ex = Assert.Throws<MeetingRuleViolation>(() =>
            MeetingRules.Schedule(MeetingType.ONLINE.ToString(), null, "https://meet.google.com/abc", start, end, _now));
        Assert.Equal("INVALID_MEETING_SCHEDULE", ex.Message);
    }

    [Fact(DisplayName = "FN-042-01-TC02: ONLINE thiếu URL hợp lệ hoặc OFFLINE thiếu địa điểm")]
    public void FN042_01_TC02_MeetingRules_Schedule_MissingRequiredInfo_ThrowsException()
    {
        var start = _now.AddHours(1);
        var end = _now.AddHours(2);

        var exOnline = Assert.Throws<MeetingRuleViolation>(() =>
            MeetingRules.Schedule(MeetingType.ONLINE.ToString(), null, null, start, end, _now));
        Assert.Equal("INVALID_MEETING_URL", exOnline.Message);

        var exOffline = Assert.Throws<MeetingRuleViolation>(() =>
            MeetingRules.Schedule(MeetingType.OFFLINE.ToString(), null, null, start, end, _now));
        Assert.Equal("INVALID_OFFLINE_MEETING_LOCATION", exOffline.Message);
    }

    [Fact(DisplayName = "FN-042-02-TC01: Các bên cần thiết nhận lời")]
    public void FN042_02_TC01_Meeting_ConfirmIfReady_BothPartiesAccepted_Confirmed()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var pair = CompanyPair.Create(c1, c2);

        var meeting = Meeting.Create(Guid.NewGuid(), Guid.NewGuid(), "Hop giao thuong", null, "ONLINE", null, "https://meet.com/xyz", _now.AddDays(1), _now.AddDays(1).AddHours(1), _now);
        var p1 = MeetingParticipant.Invite(meeting.MeetingId, c1, Guid.NewGuid(), _now);
        var p2 = MeetingParticipant.Invite(meeting.MeetingId, c2, Guid.NewGuid());
        p2.Respond(p2.AccountId, accept: true, _now);

        var confirmed = meeting.ConfirmIfReady([p1, p2], pair);
        Assert.True(confirmed);
        Assert.Equal(MeetingStatus.CONFIRMED, meeting.Status);
    }

    [Fact(DisplayName = "FN-042-02-TC02: Phản hồi thay người tham gia khác")]
    public void FN042_02_TC02_MeetingParticipant_Respond_OtherAccount_ThrowsException()
    {
        var p = MeetingParticipant.Invite(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var otherAccount = Guid.NewGuid();

        var ex = Assert.Throws<MeetingRuleViolation>(() =>
            p.Respond(otherAccount, accept: true, _now));
        Assert.Equal("MEETING_OWN_RESPONSE_REQUIRED", ex.Message);
    }

    [Fact(DisplayName = "FN-042-02-TC03: Đổi lịch hợp lệ")]
    public void FN042_02_TC03_Meeting_Reschedule_Valid_ResetsParticipantsAndUpdatesTime()
    {
        var creator = Guid.NewGuid();
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var meeting = Meeting.Create(Guid.NewGuid(), creator, "Hop", null, "ONLINE", null, "https://meet.com/xyz", _now.AddDays(1), _now.AddDays(1).AddHours(1), _now);
        var p1 = MeetingParticipant.Invite(meeting.MeetingId, c1, creator, _now);
        var p2 = MeetingParticipant.Invite(meeting.MeetingId, c2, Guid.NewGuid());

        var newStart = _now.AddDays(2);
        var newEnd = newStart.AddHours(1);

        meeting.Reschedule(creator, 0, newStart, newEnd, _now, [p1, p2]);

        Assert.Equal(newStart, meeting.StartsAt);
        Assert.Equal(newEnd, meeting.EndsAt);
        Assert.Equal(MeetingStatus.PROPOSED, meeting.Status);
    }

    [Fact(DisplayName = "FN-042-03-TC01: Hoàn tất khi chưa đáp ứng thời gian/trạng thái")]
    public void FN042_03_TC01_Meeting_Complete_BeforeStart_ThrowsException()
    {
        var meeting = Meeting.Create(Guid.NewGuid(), Guid.NewGuid(), "Hop", null, "ONLINE", null, "https://meet.com/xyz", _now.AddDays(1), _now.AddDays(1).AddHours(1), _now);

        var ex = Assert.Throws<MeetingRuleViolation>(() =>
            meeting.Complete(0, _now));
        Assert.Equal("MEETING_COMPLETION_NOT_ALLOWED", ex.Message);
    }

    [Fact(DisplayName = "FN-042-03-TC02: Hủy lịch hẹn hợp lệ")]
    public void FN042_03_TC02_Meeting_Cancel_ActiveMeeting_Success()
    {
        var meeting = Meeting.Create(Guid.NewGuid(), Guid.NewGuid(), "Hop", null, "ONLINE", null, "https://meet.com/xyz", _now.AddDays(1), _now.AddDays(1).AddHours(1), _now);

        meeting.Cancel(0);

        Assert.Equal(MeetingStatus.CANCELLED, meeting.Status);
    }

    // --- Bổ sung Report 5: ca Normal/Abnormal/Boundary còn thiếu ---

    [Fact(DisplayName = "FN-035-02-TC07: Tạm ẩn bài còn ở DRAFT")]
    public void FN035_02_TC07_BusinessNeed_Pause_Draft_ThrowsInvalidTransition()
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de", "Mo ta", "SELL"),
            [Guid.NewGuid()], _now);

        var ex = Assert.Throws<BusinessNeedRuleViolation>(() => need.Pause(0, _now));
        Assert.Equal("INVALID_NEED_TRANSITION", ex.Message);
        Assert.Equal(BusinessNeedStatus.DRAFT, need.Status);
    }

    [Fact(DisplayName = "FN-035-03-TC03: Đổi hạn hiển thị khi bài ACTIVE còn hạn")]
    public void FN035_03_TC03_BusinessNeed_ChangeExpiry_ActiveNotEnded_UpdatesExpiry()
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"),
            [Guid.NewGuid()], _now, _now.AddDays(5));
        need.Activate(0, _now);

        need.ChangeExpiry(1, _now.AddDays(20), _now.AddDays(1));

        Assert.Equal(_now.AddDays(20), need.ExpiresAt);
        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
        Assert.Equal(2, need.Version);
    }

    [Fact(DisplayName = "FN-035-03-TC04: Hạn hiển thị mới bằng đúng thời điểm hiện tại")]
    public void FN035_03_TC04_BusinessNeed_ChangeExpiry_EqualsNow_ThrowsInvalidExpiry()
    {
        var need = BusinessNeed.Create(Guid.NewGuid(), Guid.NewGuid(),
            new BusinessNeedDetails("Tieu de", "Mo ta", "BUY"),
            [Guid.NewGuid()], _now, _now.AddDays(5));
        need.Activate(0, _now);
        var at = _now.AddDays(1);

        var ex = Assert.Throws<BusinessNeedRuleViolation>(() => need.ChangeExpiry(1, at, at));
        Assert.Equal("INVALID_NEED_EXPIRY", ex.Message);
        Assert.Equal(_now.AddDays(5), need.ExpiresAt);
    }

    [Fact(DisplayName = "FN-040-03-TC02: Gửi lại lời mời sau khi hết cooldown")]
    public void FN040_03_TC02_Connection_RequestAgain_AfterCooldown_BecomesPending()
    {
        var requester = Guid.NewGuid();
        var target = Guid.NewGuid();
        var conn = Connection.Request(requester, target, _now);
        conn.Transition(target, ConnectionStatus.DECLINED, 0, _now);

        conn.RequestAgain(requester, _now.AddDays(8), TimeSpan.FromDays(7));

        Assert.Equal(ConnectionStatus.PENDING, conn.Status);
        Assert.Equal(requester, conn.RequestedByCompanyId);
        Assert.Null(conn.ClosedAt);
        Assert.Equal(2, conn.Version);
    }

    [Fact(DisplayName = "FN-040-03-TC03: Gửi lại đúng mốc kết thúc cooldown")]
    public void FN040_03_TC03_Connection_RequestAgain_ExactCooldownEnd_Allowed()
    {
        var requester = Guid.NewGuid();
        var target = Guid.NewGuid();
        var conn = Connection.Request(requester, target, _now);
        conn.Transition(target, ConnectionStatus.DECLINED, 0, _now);

        conn.RequestAgain(target, _now.AddDays(7), TimeSpan.FromDays(7));

        Assert.Equal(ConnectionStatus.PENDING, conn.Status);
        Assert.Equal(target, conn.RequestedByCompanyId);
    }

    [Fact(DisplayName = "FN-040-04-TC06: Bên chặn bỏ chặn đúng version")]
    public void FN040_04_TC06_Connection_Unblock_ByBlocker_ClosesConnection()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var conn = Connection.Request(c1, c2, _now);
        conn.Transition(c2, ConnectionStatus.CONNECTED, 0, _now);
        conn.Transition(c2, ConnectionStatus.BLOCKED, 1, _now.AddHours(1));
        Assert.Equal(c2, conn.BlockedByCompanyId);

        conn.Unblock(c2, 2, _now.AddHours(2));

        Assert.Equal(ConnectionStatus.CLOSED, conn.Status);
        Assert.Null(conn.BlockedByCompanyId);
        Assert.Equal(_now.AddHours(2), conn.ClosedAt);
    }

    [Fact(DisplayName = "FN-040-04-TC07: Bỏ chặn kết nối không ở trạng thái BLOCKED")]
    public void FN040_04_TC07_Connection_Unblock_NotBlocked_ThrowsStateConflict()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var conn = Connection.Request(c1, c2, _now);
        conn.Transition(c2, ConnectionStatus.CONNECTED, 0, _now);

        var ex = Assert.Throws<NetworkingRuleViolation>(() => conn.Unblock(c1, 1, _now));
        Assert.Equal("CONNECTION_STATE_CONFLICT", ex.Message);
        Assert.Equal(ConnectionStatus.CONNECTED, conn.Status);
    }

    [Fact(DisplayName = "FN-041-01-TC02: Bên tham gia mở conversation trên kết nối CONNECTED")]
    public void FN041_01_TC02_Conversation_Open_ParticipantConnected_Active()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var conn = Connection.Request(c1, c2, _now);
        conn.Transition(c2, ConnectionStatus.CONNECTED, 0, _now);

        var conversation = Conversation.Open(conn, c1, _now);

        Assert.Equal(ConversationStatus.ACTIVE, conversation.Status);
        Assert.Equal(conn.ConnectionId, conversation.ConnectionId);
        Assert.Equal(conn.CompanyAId, conversation.CompanyAId);
        Assert.Equal(conn.CompanyBId, conversation.CompanyBId);
    }

    [Fact(DisplayName = "FN-041-01-TC03: Mở conversation khi kết nối còn PENDING")]
    public void FN041_01_TC03_Conversation_Open_PendingConnection_ThrowsNotConnected()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var conn = Connection.Request(c1, c2, _now);

        var ex = Assert.Throws<MessagingRuleViolation>(() => Conversation.Open(conn, c1, _now));
        Assert.Equal("CONNECTION_NOT_CONNECTED", ex.Message);
    }

    [Fact(DisplayName = "FN-041-03-TC03: Nhận tin rồi đọc lần đầu")]
    public void FN041_03_TC03_MessageReceipt_DeliverThenRead_RecordsBothTimes()
    {
        var receipt = MessageReceipt.Create(Guid.NewGuid(), Guid.NewGuid());

        receipt.Acknowledge(read: false, _now);
        Assert.Equal(_now, receipt.DeliveredAt);
        Assert.Null(receipt.ReadAt);
        Assert.True(MessagingPolicy.IsUnread(Guid.NewGuid(), Guid.NewGuid(), receipt.ReadAt));

        receipt.Acknowledge(read: true, _now.AddMinutes(3));
        Assert.Equal(_now, receipt.DeliveredAt);
        Assert.Equal(_now.AddMinutes(3), receipt.ReadAt);
    }

    [Fact(DisplayName = "FN-042-01-TC05: Lịch hẹn ONLINE/OFFLINE hợp lệ")]
    public void FN042_01_TC05_MeetingRules_Schedule_ValidOnlineAndOffline_ReturnsType()
    {
        var start = _now.AddDays(1);
        var end = start.AddHours(1);

        Assert.Equal(MeetingType.ONLINE,
            MeetingRules.Schedule("ONLINE", null, "https://meet.google.com/abc", start, end, _now));
        Assert.Equal(MeetingType.OFFLINE,
            MeetingRules.Schedule("OFFLINE", "Tầng 5, 12 Duy Tân, Hà Nội", null, start, end, _now));
    }

    [Fact(DisplayName = "FN-042-01-TC04: Thời điểm bắt đầu bằng đúng hiện tại")]
    public void FN042_01_TC04_MeetingRules_Schedule_StartEqualsNow_ThrowsInvalidSchedule()
    {
        var ex = Assert.Throws<MeetingRuleViolation>(() =>
            MeetingRules.Schedule("ONLINE", null, "https://meet.google.com/abc", _now, _now.AddHours(1), _now));
        Assert.Equal("INVALID_MEETING_SCHEDULE", ex.Message);
    }
}
