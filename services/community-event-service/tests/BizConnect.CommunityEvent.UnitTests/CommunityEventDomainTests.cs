using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Surveys;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Surveys;
using BizConnect.CommunityEvent.Domain.Voting;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public class CommunityEventDomainTests
{
    private readonly DateTimeOffset _t0 = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);

    private sealed class FakeActor : ICurrentActor
    {
        public bool IsAuthenticated { get; set; } = true;
        public Guid? AccountId { get; set; } = Guid.NewGuid();
        public string? Role { get; set; } = "ASSOCIATION_ADMIN";
        public IReadOnlySet<string> Permissions { get; set; } = new HashSet<string>();
        public Guid? TenantId { get; set; } = Guid.NewGuid();
        public Guid? CompanyId { get; set; } = Guid.NewGuid();
        public string? Scope { get; set; } = "TENANT";
    }

    private sealed class FakeMembershipBoundary : IContentMembershipBoundary
    {
        public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) =>
            Task.FromResult(true);

        public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct) =>
            Task.FromResult(new ContentReaderContext(tenantId, accountId, companyId, true, true, [Guid.NewGuid()]));
    }

    private sealed class FakeEventBoundary : IEventParticipantBoundary
    {
        public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
            Task.FromResult(new EventParticipantContext(tenantId, accountId, companyId, true, Guid.NewGuid(), true));
        public Task<bool> HasValidConfigurationAsync(Guid tenantId, Guid eventId, CancellationToken ct) => Task.FromResult(true);
    }

    private sealed class FakeVotingFeatureGate : IVotingFeatureGate
    {
        public Task<bool> IsEnabledAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(true);
    }

    private sealed class FakeVotingResolver : IVotingMembershipResolver
    {
        public Task<VotingMembershipIdentity?> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct) =>
            Task.FromResult<VotingMembershipIdentity?>(new VotingMembershipIdentity(tenantId, accountId, companyId, Guid.NewGuid()));
    }

    // ==========================================
    // 1-5: FN-045 Article Tests
    // ==========================================

    [Fact(DisplayName = "FN-045-02-TC01: Bài nháp được xuất bản đủ điều kiện")]
    public void FN045_02_TC01_Article_Publish_DraftToPublished_Success()
    {
        var article = Article.Create(Guid.NewGuid(), Guid.NewGuid(), "Tieu de", "Tom tat", "Noi dung bai viet hop le", ContentVisibility.PUBLIC, [], _t0);
        article.Publish(_t0.AddMinutes(5));

        Assert.Equal(ArticleStatus.PUBLISHED, article.Status);
        Assert.NotNull(article.PublishedAt);
    }

    [Fact(DisplayName = "FN-045-02-TC02: Lưu trữ bài PUBLISHED")]
    public void FN045_02_TC02_Article_Archive_PublishedToArchived_Success()
    {
        var article = Article.Create(Guid.NewGuid(), Guid.NewGuid(), "Tieu de", "Tom tat", "Noi dung bai viet hop le", ContentVisibility.PUBLIC, [], _t0);
        article.Publish(_t0.AddMinutes(5));
        article.Archive(_t0.AddMinutes(10));

        Assert.Equal(ArticleStatus.ARCHIVED, article.Status);
    }

    [Fact(DisplayName = "FN-045-02-TC03: Khôi phục bài ARCHIVED")]
    public void FN045_02_TC03_Article_Restore_ArchivedToPublished_Success()
    {
        var article = Article.Create(Guid.NewGuid(), Guid.NewGuid(), "Tieu de", "Tom tat", "Noi dung bai viet hop le", ContentVisibility.PUBLIC, [], _t0);
        article.Publish(_t0.AddMinutes(5));
        article.Archive(_t0.AddMinutes(10));
        article.Restore(_t0.AddMinutes(15));

        Assert.Equal(ArticleStatus.PUBLISHED, article.Status);
    }

    [Fact(DisplayName = "FN-045-01-TC01: Sửa/xuất bản bằng version cũ")]
    public void FN045_01_TC01_Article_EnsureVersion_StaleVersion_ThrowsException()
    {
        var article = Article.Create(Guid.NewGuid(), Guid.NewGuid(), "Tieu de", "Tom tat", "Noi dung bai viet hop le", ContentVisibility.PUBLIC, [], _t0);
        Assert.Throws<ContentStateException>(() => article.EnsureVersion(999));
    }

    [Fact(DisplayName = "FN-045-01-TC02: Nội dung hoặc visibility không hợp lệ")]
    public void FN045_01_TC02_Article_Create_InvalidTitle_ThrowsException()
    {
        Assert.Throws<InputValidationException>(() =>
            Article.Create(Guid.NewGuid(), Guid.NewGuid(), "   ", null, "Noi dung hop le", ContentVisibility.PUBLIC, [], _t0));
    }

    // ==========================================
    // 6-12: FN-049 Event Lifecycle Tests
    // ==========================================

    [Fact(DisplayName = "FN-049-01-TC01: Lịch kết thúc trước bắt đầu")]
    public void FN049_01_TC01_Event_Create_EndBeforeStart_ThrowsException()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(2), _t0.AddHours(1), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddHours(1), "Mo ta", "Hoi truong A");
        var ex = Assert.Throws<InputValidationException>(() => Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0));
        Assert.Equal("EVENT_TIME_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-049-01-TC02: Sức chứa âm hoặc cấu hình URL sai")]
    public void FN049_01_TC02_Event_Create_NegativeCapacity_ThrowsException()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(1), _t0.AddHours(3), ContentVisibility.PUBLIC, false, -1, _t0.AddHours(-2), _t0.AddHours(0), "Mo ta", "Hoi truong A");
        var ex = Assert.Throws<InputValidationException>(() => Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0));
        Assert.Equal("EVENT_CAPACITY_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-049-02-TC01: DRAFT được publish đủ thông tin")]
    public void FN049_02_TC01_Event_Transition_Publish_Success()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(1), _t0.AddHours(3), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddHours(0), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-3));
        evt.Transition("publish", _t0.AddHours(-2));

        Assert.Equal(EventStatus.PUBLISHED, evt.Status);
    }

    [Fact(DisplayName = "FN-049-02-TC02: PUBLISHED mở đăng ký")]
    public void FN049_02_TC02_Event_Transition_Open_Success()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(1), _t0.AddHours(3), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddHours(0), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-3));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        Assert.Equal(EventStatus.OPEN, evt.Status);
    }

    [Fact(DisplayName = "FN-049-02-TC03: OPEN đóng đăng ký")]
    public void FN049_02_TC03_Event_Transition_Close_Success()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(1), _t0.AddHours(3), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddHours(0), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-3));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));
        evt.Transition("close", _t0);

        Assert.Equal(EventStatus.CLOSED, evt.Status);
    }

    [Fact(DisplayName = "FN-049-03-TC01: CLOSED hoàn tất theo thời gian hợp lệ")]
    public void FN049_03_TC01_Event_Transition_Complete_Success()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(1), _t0.AddHours(3), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddHours(0), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-3));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));
        evt.Transition("close", _t0);
        evt.Transition("complete", _t0.AddHours(4));

        Assert.Equal(EventStatus.COMPLETED, evt.Status);
    }

    [Fact(DisplayName = "FN-049-03-TC02: Chuyển khỏi COMPLETED/CANCELLED bằng action hoạt động")]
    public void FN049_03_TC02_Event_Transition_FromCompleted_ThrowsException()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(1), _t0.AddHours(3), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddHours(0), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-3));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));
        evt.Transition("close", _t0);
        evt.Transition("complete", _t0.AddHours(4));

        Assert.Throws<EventStateException>(() => evt.Transition("open", _t0.AddHours(5)));
    }

    // ==========================================
    // 13-19: FN-050 Registration Tests
    // ==========================================

    [Fact(DisplayName = "FN-050-01-TC01: Đăng ký đúng mốc hết hạn")]
    public void FN050_01_TC01_Event_EnsureRegistrationOpen_AtCloseTime_ThrowsException()
    {
        var closeAt = _t0.AddHours(1);
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(2), _t0.AddHours(4), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-1), closeAt, "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        Assert.Throws<EventStateException>(() => evt.EnsureRegistrationOpen(closeAt));
    }

    [Fact(DisplayName = "FN-050-01-TC02: Đăng ký có phí chưa trả")]
    public void FN050_01_TC02_EventRegistration_Create_PaidEvent_PendingPayment()
    {
        var config = new EventConfiguration("Hoi nghi co phi", _t0.AddHours(2), _t0.AddHours(4), ContentVisibility.PUBLIC, true, 50, _t0.AddHours(-1), _t0.AddHours(1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, _t0);
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, reg.Status);
        Assert.NotNull(reg.HoldExpiresAt);
    }

    [Fact(DisplayName = "FN-050-01-TC03: Đăng ký miễn phí đủ điều kiện")]
    public void FN050_01_TC03_EventRegistration_Create_FreeEvent_Confirmed()
    {
        var config = new EventConfiguration("Hoi nghi mien phi", _t0.AddHours(2), _t0.AddHours(4), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-1), _t0.AddHours(1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, _t0);
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);
    }

    [Fact(DisplayName = "FN-050-01-TC04: Sự kiện Billing không đúng invoice")]
    public void FN050_01_TC04_EventRegistration_ConfirmVerifiedPayment_MismatchedInvoice_ThrowsException()
    {
        var config = new EventConfiguration("Hoi nghi co phi", _t0.AddHours(2), _t0.AddHours(4), ContentVisibility.PUBLIC, true, 50, _t0.AddHours(-1), _t0.AddHours(1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, _t0);
        var inv1 = Guid.NewGuid();
        reg.RecordInvoice(inv1);

        var inv2 = Guid.NewGuid();
        var ex = Assert.Throws<EventStateException>(() => reg.ConfirmVerifiedPayment(evt, inv2, 0));
        Assert.Equal("Invoice reference mismatch.", ex.Message);
    }

    [Fact(DisplayName = "FN-050-01-TC05: Thanh toán được xác minh đúng đăng ký")]
    public void FN050_01_TC05_EventRegistration_ConfirmVerifiedPayment_CorrectInvoice_Confirmed()
    {
        var config = new EventConfiguration("Hoi nghi co phi", _t0.AddHours(2), _t0.AddHours(4), ContentVisibility.PUBLIC, true, 50, _t0.AddHours(-1), _t0.AddHours(1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, _t0);
        var inv1 = Guid.NewGuid();
        reg.RecordInvoice(inv1);

        reg.ConfirmVerifiedPayment(evt, inv1, 0);
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);
    }

    [Fact(DisplayName = "FN-050-01-TC06: Hạn giữ chỗ của đăng ký có phí")]
    public void FN050_01_TC06_EventRegistration_HoldDeadline_CalculatesMinWindow()
    {
        var config = new EventConfiguration("Hoi nghi co phi", _t0.AddHours(1), _t0.AddHours(3), ContentVisibility.PUBLIC, true, 50, _t0.AddHours(-1), _t0.AddMinutes(30), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        var deadline = EventRegistration.HoldDeadline(evt, _t0);
        Assert.Equal(_t0.AddMinutes(15).ToUniversalTime(), deadline);
    }

    [Fact(DisplayName = "FN-050-03-TC01: Đôn người chờ hợp lệ")]
    public void FN050_03_TC01_EventRegistration_Promote_WaitlistToConfirmed_Success()
    {
        var config = new EventConfiguration("Hoi nghi mien phi", _t0.AddHours(2), _t0.AddHours(4), ContentVisibility.PUBLIC, false, 1, _t0.AddHours(-1), _t0.AddHours(1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        // Occupied = 1 >= Capacity (1) -> WAITLISTED
        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, _t0);
        Assert.Equal(EventRegistrationStatus.WAITLISTED, reg.Status);

        // Chỗ trống mở ra: occupied = 0 < Capacity (1) -> Promote thành CONFIRMED
        reg.Promote(evt, 0, _t0.AddMinutes(5));
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);
    }

    // ==========================================
    // 20-25: FN-047 Survey Tests
    // ==========================================

    [Fact(DisplayName = "FN-047-02-TC01: Mở khảo sát chưa có cấu trúc hợp lệ")]
    public void FN047_02_TC01_Survey_Open_NoQuestions_ThrowsException()
    {
        var survey = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Khao sat", null, true, _t0.AddHours(1), _t0.AddHours(2),
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)], [], _t0);

        Assert.Throws<ArgumentException>(() => survey.Open(_t0));
    }

    [Fact(DisplayName = "FN-047-02-TC02: Mở khảo sát DRAFT hợp lệ")]
    public void FN047_02_TC02_Survey_Open_ValidDraft_Success()
    {
        var survey = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Khao sat", null, true, _t0.AddHours(1), _t0.AddHours(2),
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)],
            [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)], _t0);

        survey.Open(_t0);
        Assert.Equal(SurveyStatus.OPEN, survey.Status);
    }

    [Fact(DisplayName = "FN-047-02-TC03: Đóng khảo sát OPEN hợp lệ")]
    public void FN047_02_TC03_Survey_Close_OpenSurvey_Success()
    {
        var survey = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Khao sat", null, true, _t0.AddHours(1), _t0.AddHours(2),
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)],
            [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)], _t0);
        survey.Open(_t0);

        survey.Close(_t0.AddMinutes(30));
        Assert.Equal(SurveyStatus.CLOSED, survey.Status);
    }

    [Fact(DisplayName = "FN-047-02-TC04: Hủy khảo sát đang được phép")]
    public void FN047_02_TC04_Survey_Cancel_OpenSurvey_Cancelled()
    {
        var survey = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Khao sat", null, true, _t0.AddHours(1), _t0.AddHours(2),
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)],
            [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)], _t0);
        survey.Open(_t0);

        survey.Cancel();
        Assert.Equal(SurveyStatus.CANCELLED, survey.Status);
    }

    [Fact(DisplayName = "FN-047-03-TC01: Câu trả lời ở đúng mốc đóng")]
    public void FN047_03_TC01_Survey_AcceptsResponses_AtClosesAt_ReturnsFalse()
    {
        var opensAt = _t0.AddHours(-1);
        var closesAt = _t0;
        var survey = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Khao sat", null, true, opensAt, closesAt,
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)],
            [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)], _t0.AddHours(-2));
        survey.Open(_t0.AddHours(-1));

        Assert.False(survey.AcceptsResponses(closesAt));
        Assert.True(survey.AcceptsResponses(closesAt.AddSeconds(-1)));
    }

    [Fact(DisplayName = "FN-047-01-TC01: Chỉnh cấu trúc sau khi đã mở")]
    public void FN047_01_TC01_Survey_Update_AfterOpened_ThrowsException()
    {
        var survey = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Khao sat", null, true, _t0.AddHours(1), _t0.AddHours(2),
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)],
            [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)], _t0);
        survey.Open(_t0);

        Assert.Throws<SurveyStateException>(() =>
            survey.Update("Tieu de moi", null, true, _t0.AddHours(1), _t0.AddHours(2),
                [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)],
                [new SurveyQuestionInput("Cau hoi 2", SurveyQuestionType.TEXT, true)]));
    }

    // ==========================================
    // 26-34: FN-048 Voting Tests
    // ==========================================

    [Fact(DisplayName = "FN-048-01-TC01: Phương án trùng hoặc không đủ phương án")]
    public void FN048_01_TC01_VotingSession_Create_DuplicateOptions_ThrowsException()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(1), _t0.AddHours(2),
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Dong y"), new VotingOptionInput("Dong y")]);

        var ex = Assert.Throws<InputValidationException>(() =>
            VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0));
        Assert.Equal("VOTING_OPTIONS_DUPLICATE", ex.Code);
    }

    [Fact(DisplayName = "FN-048-01-TC02: Ngưỡng biểu quyết vượt 100%")]
    public void FN048_01_TC02_VotingSession_ValidateDecision_Exceeds100_ThrowsException()
    {
        var ex = Assert.Throws<InputValidationException>(() =>
            VotingSession.ValidateDecision("SUPERMAJORITY_PERCENT", 100.01m));
        Assert.Equal("VOTING_THRESHOLD_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-048-01-TC03: Mở phiên từ DRAFT")]
    public void FN048_01_TC03_VotingSession_Open_DraftToOpen_Success()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(1), _t0.AddHours(2),
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")]);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0);

        var voters = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var snapshot = session.Open(voters, _t0);

        Assert.Equal(VotingSessionStatus.OPEN, session.Status);
        Assert.Equal(2, snapshot.Count);
    }

    [Fact(DisplayName = "FN-048-01-TC04: Sửa cấu hình sau khi OPEN")]
    public void FN048_01_TC04_VotingSession_Update_AfterOpen_ThrowsException()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(1), _t0.AddHours(2),
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")]);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0);
        session.Open([Guid.NewGuid()], _t0);

        var newConfig = new VotingConfiguration("Bau cu sua", null, _t0.AddHours(1), _t0.AddHours(3),
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an C")]);

        Assert.Throws<VotingStateException>(() => session.Update(newConfig));
    }

    [Fact(DisplayName = "FN-048-02-TC01: Bỏ phiếu đúng thời điểm đóng")]
    public void FN048_02_TC01_VotingSession_ValidateCast_AtCloseTime_ThrowsException()
    {
        var open = _t0.AddHours(-1);
        var close = _t0;
        var config = new VotingConfiguration("Bau cu", null, open, close,
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")]);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        session.Open([Guid.NewGuid()], _t0.AddHours(-1));

        var optId = session.Options.First().VotingOptionId;
        Assert.Throws<VotingStateException>(() => session.ValidateCast(optId, close));
    }

    [Fact(DisplayName = "FN-048-01-TC05: Đóng phiên OPEN")]
    public void FN048_01_TC05_VotingSession_Close_OpenSession_Closed()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(1), _t0.AddHours(2),
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")]);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0);
        session.Open([Guid.NewGuid()], _t0);

        session.Close(_t0.AddMinutes(30));
        Assert.Equal(VotingSessionStatus.CLOSED, session.Status);
        Assert.NotNull(session.ClosedAt);
    }

    [Fact(DisplayName = "FN-048-04-TC01: Công bố kết quả phiên đã CLOSED")]
    public void FN048_04_TC01_VotingSession_Publish_ClosedSession_Published()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(1), _t0.AddHours(2),
            VotingResultVisibility.PUBLISHED_AFTER_CLOSE, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")]);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0);
        session.Open([Guid.NewGuid()], _t0);
        session.Close(_t0.AddMinutes(30));

        session.Publish(_t0.AddMinutes(40));
        Assert.NotNull(session.PublishedAt);
    }

    [Fact(DisplayName = "FN-048-04-TC02: Công bố khi chưa CLOSED")]
    public void FN048_04_TC02_VotingSession_Publish_OpenSession_ThrowsException()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(1), _t0.AddHours(2),
            VotingResultVisibility.PUBLISHED_AFTER_CLOSE, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")]);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0);
        session.Open([Guid.NewGuid()], _t0);

        Assert.Throws<VotingStateException>(() => session.Publish(_t0.AddMinutes(10)));
    }

    [Fact(DisplayName = "FN-048-03-TC01: Phiên không đủ điều kiện công nhận")]
    public void FN048_03_TC01_VotingResultCalculator_Calculate_TurnoutBelowThreshold_NoQuorum()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(1), _t0.AddHours(2),
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")],
            MinimumTurnoutPercent: 50m);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0);
        session.Open([Guid.NewGuid()], _t0);
        session.Close(_t0.AddMinutes(30));

        var optA = session.Options.First().VotingOptionId;
        var counts = new Dictionary<Guid, long> { [optA] = 4 };

        var results = VotingResultCalculator.Calculate(session, eligible: 10, counts);
        Assert.False(results.QuorumReached);
        Assert.False(results.Recognized);
    }

    // ==========================================
    // 35-40: FN-051 CheckIn & FN-049 Schedule Tests
    // ==========================================

    [Fact(DisplayName = "FN-051-02-TC01: Người có đăng ký CONFIRMED trong khung giờ")]
    public void FN051_02_TC01_CheckInPolicy_Eligible_ConfirmedRegistration_ReturnsTrue()
    {
        var config = new EventConfiguration("Hoi nghi", _t0, _t0.AddHours(2), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddMinutes(-30), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-3));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0, _t0.AddHours(-1));
        Assert.True(CheckInPolicy.Eligible(evt, reg));
    }

    [Fact(DisplayName = "FN-051-02-TC02: WAITLISTED/PENDING_PAYMENT dùng QR điểm danh")]
    public void FN051_02_TC02_CheckInPolicy_Eligible_Waitlisted_ReturnsFalse()
    {
        var config = new EventConfiguration("Hoi nghi", _t0, _t0.AddHours(2), ContentVisibility.PUBLIC, false, 1, _t0.AddHours(-2), _t0.AddMinutes(-30), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-3));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));

        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, _t0.AddHours(-1));
        Assert.False(CheckInPolicy.Eligible(evt, reg));
    }

    [Fact(DisplayName = "FN-051-02-TC03: Điểm danh đúng thời điểm bắt đầu")]
    public void FN051_02_TC03_CheckInPolicy_InWindow_AtStartsAt_ReturnsTrue()
    {
        var config = new EventConfiguration("Hoi nghi", _t0, _t0.AddHours(2), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddHours(-1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-3));

        Assert.True(CheckInPolicy.InWindow(evt, _t0));
    }

    [Fact(DisplayName = "FN-051-02-TC04: Điểm danh đúng thời điểm kết thúc")]
    public void FN051_02_TC04_CheckInPolicy_InWindow_AtEndsAt_ReturnsTrue()
    {
        var config = new EventConfiguration("Hoi nghi", _t0, _t0.AddHours(2), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddHours(-1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-3));

        Assert.True(CheckInPolicy.InWindow(evt, _t0.AddHours(2)));
    }

    [Fact(DisplayName = "FN-051-02-TC05: QR hợp lệ nhưng thuộc sự kiện khác")]
    public void FN051_02_TC05_VenueCodes_Verify_DifferentEvent_ReturnsFalse()
    {
        var key = new byte[32];
        new Random(42).NextBytes(key);
        var tenantId = Guid.NewGuid();
        var event1 = Guid.NewGuid();
        var event2 = Guid.NewGuid();

        var venueCode = VenueCodes.Issue(key, tenantId, event1, _t0);
        Assert.False(VenueCodes.Verify(key, venueCode.Code, tenantId, event2, _t0));
        Assert.True(VenueCodes.Verify(key, venueCode.Code, tenantId, event1, _t0));
    }

    [Fact(DisplayName = "FN-049-01-TC03: Thời điểm kết thúc trước bắt đầu hoặc thời gian công bố đã qua")]
    public void FN049_01_TC03_Event_Create_InvalidSchedule_ThrowsException()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(2), _t0.AddHours(1), ContentVisibility.PUBLIC, false, 50, _t0.AddHours(-2), _t0.AddHours(1), "Mo ta", "Hoi truong A");
        var ex = Assert.Throws<InputValidationException>(() => Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0));
        Assert.Equal("EVENT_TIME_INVALID", ex.Code);
    }

    // ==========================================
    // 41-50: Access / Permission / Authorization Tests
    // ==========================================

    [Fact(DisplayName = "UT-CE-005-TC01: CUSTOM thuộc T1 thiếu quyền quản trị nội dung")]
    public void UTCE005_TC01_CommunityAccessAuthorizer_CustomMissingPermission_ThrowsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = tenantId,
            Role = "CUSTOM",
            Scope = "TENANT",
            Permissions = new HashSet<string>()
        };
        var authorizer = new CommunityAccessAuthorizer(actor);

        Assert.Throws<ForbiddenException>(() =>
            authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE));
    }

    [Fact(DisplayName = "FN-047-03-TC02: Quy tắc quyền của handler — Tham gia và theo dõi khảo sát")]
    public void FN047_03_TC02_SurveyAccess_EnsureParticipant_SuperAdminNoCompany_ThrowsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = tenantId,
            Role = "SUPER_ADMIN",
            Scope = "PLATFORM",
            CompanyId = null
        };
        var access = new SurveyAccess(actor, new FakeMembershipBoundary());

        Assert.Throws<ForbiddenException>(() => access.EnsureParticipant(tenantId));
    }

    [Fact(DisplayName = "FN-048-02-TC02: Quy tắc quyền của handler — Bỏ phiếu và xem trạng thái tham gia")]
    public async Task FN048_02_TC02_VotingAccess_ParticipantAsync_NoCompany_ThrowsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = tenantId,
            Role = "SUPER_ADMIN",
            Scope = "PLATFORM",
            CompanyId = null
        };
        var authorizer = new CommunityAccessAuthorizer(actor);
        var access = new VotingAccess(actor, authorizer, new FakeVotingFeatureGate(), new FakeVotingResolver());

        await Assert.ThrowsAsync<ForbiddenException>(() => access.ParticipantAsync(tenantId, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-051-03-TC01: Quy tắc quyền của handler — Quản lý người tham dự và điểm danh")]
    public void FN051_03_TC01_CheckInAccess_Staff_DifferentTenant_ThrowsForbidden()
    {
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = t2,
            Role = "ASSOCIATION_ADMIN",
            Scope = "TENANT"
        };
        var authorizer = new CommunityAccessAuthorizer(actor);
        var access = new CheckInAccess(actor, authorizer);

        Assert.Throws<ForbiddenException>(() => access.Staff(t1, read: false));
    }

    [Fact(DisplayName = "FN-051-02-TC06: Quy tắc quyền của handler — Quét QR sự kiện để điểm danh")]
    public void FN051_02_TC06_CheckInAccess_Participant_NoCompany_ThrowsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = tenantId,
            Role = "SUPER_ADMIN",
            Scope = "PLATFORM",
            CompanyId = null
        };
        var authorizer = new CommunityAccessAuthorizer(actor);
        var access = new CheckInAccess(actor, authorizer);

        Assert.Throws<ForbiddenException>(() => access.Participant(tenantId));
    }

    [Fact(DisplayName = "FN-050-01-TC07: AA không có authority COMPANY tham gia sự kiện")]
    public async Task FN050_01_TC07_EventAccess_ResolveAsync_NoCompany_ThrowsForbidden()
    {
        var tenantId = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = tenantId,
            Role = "ASSOCIATION_ADMIN",
            Scope = "TENANT",
            CompanyId = null
        };
        var authorizer = new CommunityAccessAuthorizer(actor);
        var access = new EventAccess(actor, authorizer, new FakeEventBoundary());

        await Assert.ThrowsAsync<ForbiddenException>(() => access.ResolveAsync(tenantId, CancellationToken.None));
    }

    [Fact(DisplayName = "UT-CE-005-TC02: CUSTOM đúng tenant có quyền nội dung")]
    public void UTCE005_TC02_CommunityAccessAuthorizer_CustomWithPermission_Success()
    {
        var tenantId = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = tenantId,
            Role = "CUSTOM",
            Scope = "TENANT",
            Permissions = new HashSet<string> { CommunityPermissions.CONTENT_MANAGE }
        };
        var authorizer = new CommunityAccessAuthorizer(actor);

        authorizer.EnsureTenantPermission(tenantId, CommunityPermissions.CONTENT_MANAGE);
    }

    [Fact(DisplayName = "FN-047-03-TC03: Business có COMPANY scope tham gia khảo sát")]
    public void FN047_03_TC03_SurveyAccess_EnsureParticipant_BusinessOwner_Success()
    {
        var tenantId = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = tenantId,
            Role = "BUSINESS_OWNER",
            Scope = "COMPANY",
            CompanyId = Guid.NewGuid()
        };
        var access = new SurveyAccess(actor, new FakeMembershipBoundary());

        access.EnsureParticipant(tenantId);
    }

    [Fact(DisplayName = "FN-051-03-TC02: AA của T1 được điểm danh quản trị")]
    public void FN051_03_TC02_CheckInAccess_Staff_SameTenant_Success()
    {
        var tenantId = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = tenantId,
            Role = "ASSOCIATION_ADMIN",
            Scope = "TENANT"
        };
        var authorizer = new CommunityAccessAuthorizer(actor);
        var access = new CheckInAccess(actor, authorizer);

        access.Staff(tenantId, read: false);
    }

    [Fact(DisplayName = "FN-051-02-TC07: Business có COMPANY scope tự điểm danh")]
    public void FN051_02_TC07_CheckInAccess_Participant_BusinessOwner_Success()
    {
        var tenantId = Guid.NewGuid();
        var actor = new FakeActor
        {
            TenantId = tenantId,
            Role = "BUSINESS_OWNER",
            Scope = "COMPANY",
            CompanyId = Guid.NewGuid()
        };
        var authorizer = new CommunityAccessAuthorizer(actor);
        var access = new CheckInAccess(actor, authorizer);

        access.Participant(tenantId);
    }

    // ==========================================
    // Bổ sung Report 5: ca Normal/Abnormal/Boundary còn thiếu
    // ==========================================

    [Fact(DisplayName = "FN-045-01-TC03: Soạn tin hợp lệ cho hội viên")]
    public void FN045_01_TC03_Article_Create_ValidMembersOnly_Draft()
    {
        var tenant = Guid.NewGuid();
        var article = Article.Create(tenant, Guid.NewGuid(), "Thong bao hop thuong nien", "Tom tat",
            "Noi dung chi tiet", ContentVisibility.MEMBERS_ONLY, [], _t0);

        Assert.Equal(ArticleStatus.DRAFT, article.Status);
        Assert.Equal(tenant, article.TenantId);
        Assert.Equal(ContentVisibility.MEMBERS_ONLY, article.Visibility);
        Assert.Null(article.PublishedAt);
    }

    [Fact(DisplayName = "FN-045-01-TC04: Tiêu đề tin đúng 300 và 301 ký tự")]
    public void FN045_01_TC04_Article_Create_TitleLengthBoundary()
    {
        var atMax = Article.Create(Guid.NewGuid(), Guid.NewGuid(), new string('A', 300), null,
            "Noi dung", ContentVisibility.PUBLIC, [], _t0);
        Assert.Equal(300, atMax.Title.Length);

        Assert.Throws<InputValidationException>(() =>
            Article.Create(Guid.NewGuid(), Guid.NewGuid(), new string('A', 301), null,
                "Noi dung", ContentVisibility.PUBLIC, [], _t0));
    }

    [Fact(DisplayName = "FN-045-02-TC07: Lưu trữ bài còn DRAFT")]
    public void FN045_02_TC07_Article_Archive_Draft_ThrowsStateException()
    {
        var article = Article.Create(Guid.NewGuid(), Guid.NewGuid(), "Tieu de", null,
            "Noi dung", ContentVisibility.PUBLIC, [], _t0);

        Assert.Throws<ContentStateException>(() => article.Archive(_t0.AddMinutes(1)));
        Assert.Equal(ArticleStatus.DRAFT, article.Status);
    }

    [Fact(DisplayName = "FN-047-01-TC02: Sửa khảo sát DRAFT")]
    public void FN047_01_TC02_Survey_Update_Draft_ReplacesStructure()
    {
        var survey = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Khao sat", null, false, _t0.AddHours(1), _t0.AddHours(2),
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)],
            [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)], _t0);

        survey.Update("Khao sat sau su kien", "Mo ta moi", true, _t0.AddHours(1), _t0.AddDays(2),
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)],
            [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true),
             new SurveyQuestionInput("Gop y", SurveyQuestionType.TEXT, false)]);

        Assert.Equal(SurveyStatus.DRAFT, survey.Status);
        Assert.Equal("Khao sat sau su kien", survey.Title);
        Assert.True(survey.AnonymousResponse);
        Assert.Equal(2, survey.Questions.Count);
    }

    [Fact(DisplayName = "FN-048-02-TC06: Bỏ phiếu trong khung giờ mở")]
    public void FN048_02_TC06_VotingSession_ValidateCast_WithinWindow_Accepted()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(-1), _t0.AddHours(1),
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")]);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        session.Open([Guid.NewGuid()], _t0.AddHours(-1));

        var optId = session.Options.First().VotingOptionId;
        var ex = Record.Exception(() => session.ValidateCast(optId, _t0));

        Assert.Null(ex);
        Assert.Equal(VotingSessionStatus.OPEN, session.Status);
    }

    [Fact(DisplayName = "FN-048-02-TC07: Phương án không thuộc phiên")]
    public void FN048_02_TC07_VotingSession_ValidateCast_ForeignOption_ThrowsArgument()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(-1), _t0.AddHours(1),
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")]);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        session.Open([Guid.NewGuid()], _t0.AddHours(-1));

        Assert.Throws<ArgumentException>(() => session.ValidateCast(Guid.NewGuid(), _t0));
    }

    [Fact(DisplayName = "FN-048-03-TC02: Phiên đã đóng đạt ngưỡng tham gia")]
    public void FN048_03_TC02_VotingResultCalculator_Calculate_QuorumReached_Recognized()
    {
        var config = new VotingConfiguration("Bau cu", null, _t0.AddHours(1), _t0.AddHours(2),
            VotingResultVisibility.INTERNAL_ONLY, "HIGHEST_VOTES", null,
            [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")],
            MinimumTurnoutPercent: 50m);
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0);
        session.Open([Guid.NewGuid()], _t0);
        session.Close(_t0.AddMinutes(30));

        var optA = session.Options.First().VotingOptionId;
        var optB = session.Options.Last().VotingOptionId;
        var counts = new Dictionary<Guid, long> { [optA] = 4, [optB] = 1 };

        var results = VotingResultCalculator.Calculate(session, eligible: 10, counts);

        Assert.Equal(5, results.RequiredVotes);
        Assert.True(results.QuorumReached);
        Assert.True(results.Recognized);
        Assert.Equal(50m, results.TurnoutPercentage);
        Assert.Equal([optA], results.Decision!.QualifyingOptionIds);
        Assert.False(results.Decision.IsTie);
    }

    [Fact(DisplayName = "FN-049-01-TC04: Tạo sự kiện hợp lệ")]
    public void FN049_01_TC04_Event_Create_ValidConfiguration_Draft()
    {
        var config = new EventConfiguration("Hoi nghi giao thuong", _t0.AddDays(7), _t0.AddDays(7).AddHours(3),
            ContentVisibility.MEMBERS_ONLY, false, 100, _t0.AddDays(1), _t0.AddDays(6), "Mo ta", "Hoi truong A");

        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0);

        Assert.Equal(EventStatus.DRAFT, evt.Status);
        Assert.Equal(100, evt.Capacity);
        Assert.Equal(_t0.AddDays(7), evt.StartsAt);
        Assert.Equal(_t0.AddDays(6), evt.RegistrationClosesAt);
    }

    [Fact(DisplayName = "FN-049-02-TC04: Mở đăng ký khi sự kiện còn DRAFT")]
    public void FN049_02_TC04_Event_Transition_OpenFromDraft_ThrowsStateException()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(5), _t0.AddHours(7), ContentVisibility.PUBLIC, false, 50,
            null, null, "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0);

        Assert.Throws<EventStateException>(() => evt.Transition("open", _t0));
        Assert.Equal(EventStatus.DRAFT, evt.Status);
    }

    [Fact(DisplayName = "FN-050-03-TC02: Đôn người chờ khi vẫn hết chỗ")]
    public void FN050_03_TC02_EventRegistration_Promote_StillFull_ThrowsStateException()
    {
        var config = new EventConfiguration("Hoi nghi", _t0.AddHours(2), _t0.AddHours(4), ContentVisibility.PUBLIC, false, 1,
            _t0.AddHours(-1), _t0.AddHours(1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, _t0.AddHours(-2));
        evt.Transition("publish", _t0.AddHours(-2));
        evt.Transition("open", _t0.AddHours(-1));
        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1, _t0);

        Assert.Throws<EventStateException>(() => reg.Promote(evt, 1, _t0.AddMinutes(5)));
        Assert.Equal(EventRegistrationStatus.WAITLISTED, reg.Status);
    }
}
