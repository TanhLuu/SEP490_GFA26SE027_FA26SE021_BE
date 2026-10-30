using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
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

// Bổ sung Report 5: nâng độ phủ nhánh ≥80% cho điểm danh, biểu quyết, đăng ký sự kiện, khảo sát và tin tức.
public class CommunityEventEdgeCaseTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);
    private static readonly byte[] Key = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray();

    private sealed class Actor : ICurrentActor
    {
        public bool IsAuthenticated { get; init; } = true;
        public Guid? AccountId { get; init; } = Guid.NewGuid();
        public string? Role { get; init; } = "BUSINESS_OWNER";
        public IReadOnlySet<string> Permissions { get; init; } = new HashSet<string>();
        public Guid? TenantId { get; init; }
        public Guid? CompanyId { get; init; } = Guid.NewGuid();
        public string? Scope { get; init; } = "COMPANY";
    }

    private sealed class NoMembership : IContentMembershipBoundary
    {
        public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) => Task.FromResult(true);
        public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct) =>
            Task.FromResult(new ContentReaderContext(tenantId, accountId, companyId, true, true, []));
    }

    private static Event OpenEvent(bool paid = false, int? capacity = 10, ContentVisibility visibility = ContentVisibility.PUBLIC)
    {
        var config = new EventConfiguration("Hoi nghi", T0.AddHours(2), T0.AddHours(4), visibility, paid, capacity,
            T0.AddHours(-1), T0.AddHours(1), "Mo ta", "Hoi truong A");
        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), config, T0.AddHours(-2));
        evt.Transition("publish", T0.AddHours(-2));
        evt.Transition("open", T0.AddHours(-1));
        return evt;
    }

    private static VotingConfiguration Voting(string rule = "HIGHEST_VOTES", decimal? threshold = null, decimal? turnout = 50m,
        VotingResultVisibility visibility = VotingResultVisibility.INTERNAL_ONLY, IReadOnlyList<VotingOptionInput>? options = null) =>
        new("Bau ban chap hanh", null, T0.AddHours(1), T0.AddHours(3), visibility, rule, threshold,
            options ?? [new VotingOptionInput("Phuong an A"), new VotingOptionInput("Phuong an B")], turnout);

    // ---------- FN-051-02 Quét QR và xem điểm danh của mình ----------

    [Fact(DisplayName = "FN-051-02-TC10: Mã điểm danh của cửa sổ hiện tại và cửa sổ liền trước")]
    public void FN051_02_TC10_VenueCodes_Verify_CurrentAndPreviousWindow_True()
    {
        var tenant = Guid.NewGuid(); var evt = Guid.NewGuid();
        var issued = VenueCodes.Issue(Key, tenant, evt, T0);

        Assert.True(VenueCodes.Verify(Key, issued.Code, tenant, evt, T0));
        Assert.True(VenueCodes.Verify(Key, issued.Code, tenant, evt, T0.AddSeconds(VenueCodes.WindowSeconds)));
    }

    [Fact(DisplayName = "FN-051-02-TC11: Mã điểm danh của sự kiện khác, đã cũ hoặc bị sửa chữ ký")]
    public void FN051_02_TC11_VenueCodes_Verify_ForeignStaleOrForged_False()
    {
        var tenant = Guid.NewGuid(); var evt = Guid.NewGuid();
        var code = VenueCodes.Issue(Key, tenant, evt, T0).Code;
        var forged = code[..^1] + (code[^1] == '0' ? '1' : '0');

        Assert.False(VenueCodes.Verify(Key, code, tenant, Guid.NewGuid(), T0));
        Assert.False(VenueCodes.Verify(Key, code, Guid.NewGuid(), evt, T0));
        Assert.False(VenueCodes.Verify(Key, code, tenant, evt, T0.AddSeconds(VenueCodes.WindowSeconds * 3)));
        Assert.False(VenueCodes.Verify(Key, forged, tenant, evt, T0));
    }

    [Fact(DisplayName = "FN-051-02-TC12: Mã điểm danh sai cấu trúc")]
    public void FN051_02_TC12_VenueCodes_Verify_Malformed_Throws()
    {
        var tenant = Guid.NewGuid(); var evt = Guid.NewGuid();
        var good = VenueCodes.Issue(Key, tenant, evt, T0).Code;
        var parts = good.Split('.');
        var badHex = string.Join('.', parts[..^1]) + "." + new string('z', 64);

        foreach (var code in new[] { null, "qr.abc", good + ".extra", "cevq1." + new string('a', 200), string.Join('.', parts[..^1]) + ".abc", badHex })
            Assert.Throws<ArgumentException>(() => VenueCodes.Verify(Key, code, tenant, evt, T0));
    }

    [Fact(DisplayName = "FN-051-02-TC13: Quyền tự điểm danh theo vai trò")]
    public void FN051_02_TC13_CheckInAccess_Participant_RoleMatrix()
    {
        var tenant = Guid.NewGuid();
        CheckInAccess Access(Actor a) => new(a, new CommunityAccessAuthorizer(a));

        Assert.Throws<UnauthenticatedException>(() => Access(new Actor { IsAuthenticated = false, TenantId = tenant }).Participant(tenant));
        Assert.Throws<ForbiddenException>(() => Access(new Actor { TenantId = Guid.NewGuid() }).Participant(tenant));
        Assert.Throws<ForbiddenException>(() => Access(new Actor { TenantId = tenant }).Participant(Guid.Empty));
        Assert.Throws<ForbiddenException>(() => Access(new Actor { TenantId = tenant, Role = "CUSTOM" }).Participant(tenant));
        Access(new Actor { TenantId = tenant, Role = "CUSTOM", Permissions = new HashSet<string> { CommunityPermissions.EVENT_REGISTER } }).Participant(tenant);
        Access(new Actor { TenantId = tenant, Role = "ASSOCIATION_ADMIN", Permissions = new HashSet<string> { CommunityPermissions.EVENT_REGISTER } }).Participant(tenant);
    }

    [Fact(DisplayName = "FN-051-02-TC14: Điểm danh đăng ký của sự kiện khác hoặc sự kiện đã hủy")]
    public void FN051_02_TC14_CheckInPolicy_Eligibility()
    {
        var evt = OpenEvent();
        var other = OpenEvent();
        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), null, 0, T0);

        Assert.True(CheckInPolicy.Accepts(evt, reg, evt.StartsAt));
        Assert.False(CheckInPolicy.Eligible(other, reg));
        Assert.False(CheckInPolicy.InWindow(evt, evt.EndsAt.AddSeconds(1)));
        evt.Transition("cancel", T0);
        Assert.False(CheckInPolicy.Eligible(evt, reg));
    }

    // ---------- FN-051-03 Điểm danh thủ công ----------

    [Fact(DisplayName = "FN-051-03-TC04: Nhân sự không có quyền điểm danh hoặc xem danh sách tham dự")]
    public void FN051_03_TC04_CheckInAccess_Staff_WithoutPermission_Forbidden()
    {
        var tenant = Guid.NewGuid();
        var custom = new Actor { TenantId = tenant, Role = "CUSTOM", Scope = "TENANT", Permissions = new HashSet<string> { CommunityPermissions.EVENT_ATTENDANCE_READ } };
        var access = new CheckInAccess(custom, new CommunityAccessAuthorizer(custom));

        access.Staff(tenant, read: true);
        Assert.Throws<ForbiddenException>(() => access.Staff(tenant));
        var anonymous = new Actor { IsAuthenticated = false, TenantId = tenant };
        Assert.Throws<UnauthenticatedException>(() => new CheckInAccess(anonymous, new CommunityAccessAuthorizer(anonymous)).Staff(tenant));
    }

    // ---------- FN-048-01 Tạo, sửa và quản lý vòng đời phiên biểu quyết ----------

    [Fact(DisplayName = "FN-048-01-TC07: Cấu hình hiển thị, ngưỡng tham gia hoặc quy tắc quyết định sai")]
    public void FN048_01_TC07_VotingSession_Create_InvalidConfiguration_Throws()
    {
        string Code(VotingConfiguration c) => Assert.Throws<InputValidationException>(() => VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), c, T0)).Code;

        Assert.Equal("VOTING_VISIBILITY_INVALID", Code(Voting(visibility: (VotingResultVisibility)9)));
        Assert.Equal("VOTING_TURNOUT_INVALID", Code(Voting(turnout: 0m)));
        Assert.Equal("VOTING_TURNOUT_INVALID", Code(Voting(turnout: 50.005m)));
        Assert.Equal("VOTING_DECISION_INVALID", Code(Voting(rule: "UNANIMOUS")));
        Assert.Equal("VOTING_THRESHOLD_INVALID", Code(Voting(rule: "SUPERMAJORITY_PERCENT", threshold: null)));
        Assert.Equal("VOTING_THRESHOLD_INVALID", Code(Voting(rule: "SUPERMAJORITY_PERCENT", threshold: 66.666m)));
        Assert.Equal("VOTING_TIME_INVALID", Code(Voting() with { ClosesAt = T0.AddHours(1) }));
        Assert.Throws<ArgumentException>(() => VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), Voting(threshold: 60m), T0));
        Assert.Throws<ArgumentException>(() => VotingSession.Create(Guid.Empty, Guid.NewGuid(), Voting(), T0));
        Assert.Throws<ArgumentException>(() => VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(),
            Voting(options: Enumerable.Range(1, 101).Select(i => new VotingOptionInput($"PA {i}")).ToList()), T0));
    }

    [Fact(DisplayName = "FN-048-01-TC08: Phiên siêu đa số 66,67% và ngưỡng tham gia 100%")]
    public void FN048_01_TC08_VotingSession_Create_SupermajorityBoundary_Valid()
    {
        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), Voting(rule: "SUPERMAJORITY_PERCENT", threshold: 66.67m, turnout: 100m), T0);

        Assert.Equal(VotingSessionStatus.DRAFT, session.Status);
        Assert.Equal(66.67m, session.ThresholdPercent);
        Assert.Equal(100m, session.MinimumTurnoutPercent);
    }

    [Fact(DisplayName = "FN-048-01-TC09: Sửa phiên đã mở, mở phiên thiếu phương án hoặc quá hạn")]
    public void FN048_01_TC09_VotingSession_Lifecycle_InvalidTransitions_Throws()
    {
        var single = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), Voting(options: [new VotingOptionInput("Duy nhat")]), T0);
        Assert.Throws<VotingStateException>(() => single.Open([Guid.NewGuid()], T0));

        var session = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), Voting(), T0);
        Assert.Throws<VotingStateException>(() => session.Open([Guid.NewGuid()], T0.AddHours(3)));
        Assert.Throws<VotingStateException>(() => session.Close(T0));

        var members = Guid.NewGuid();
        var snapshot = session.Open([members, members], T0);
        Assert.Single(snapshot);
        Assert.Throws<VotingStateException>(() => session.Update(Voting()));
        session.Cancel();
        Assert.Equal(VotingSessionStatus.CANCELLED, session.Status);
        Assert.Throws<VotingStateException>(() => session.Cancel());
    }

    // ---------- FN-048-03 Kết quả tổng hợp ----------

    [Fact(DisplayName = "FN-048-03-TC03: Quy tắc đa số đơn giản, siêu đa số và không quyết định")]
    public void FN048_03_TC03_VotingResultCalculator_DecisionRules()
    {
        VotingResults Run(string rule, decimal? threshold, long a, long b, long eligible = 10, decimal? turnout = null)
        {
            var s = VotingSession.Create(Guid.NewGuid(), Guid.NewGuid(), Voting(rule, threshold, turnout), T0);
            s.Open([Guid.NewGuid()], T0); s.Close(T0.AddMinutes(30));
            var o = s.Options.OrderBy(x => x.SortOrder).ThenBy(x => x.VotingOptionId).ToArray();
            return VotingResultCalculator.Calculate(s, eligible, new Dictionary<Guid, long> { [o[0].VotingOptionId] = a, [o[1].VotingOptionId] = b });
        }

        Assert.Single(Run("SIMPLE_MAJORITY", null, 6, 4).Decision!.QualifyingOptionIds);
        Assert.Empty(Run("SIMPLE_MAJORITY", null, 5, 5).Decision!.QualifyingOptionIds);
        Assert.Single(Run("SUPERMAJORITY_PERCENT", 60m, 6, 4).Decision!.QualifyingOptionIds);
        Assert.Null(Run("NONE", null, 6, 4).Decision);
        Assert.True(Run("HIGHEST_VOTES", null, 5, 5).Decision!.IsTie);
        var empty = Run("HIGHEST_VOTES", null, 0, 0, eligible: 0);
        Assert.Equal(0m, empty.TurnoutPercentage);
        Assert.False(empty.Recognized);
    }

    // ---------- FN-050-01 Xem và đăng ký sự kiện ----------

    [Fact(DisplayName = "FN-050-01-TC13: Đăng ký thiếu tài khoản, thiếu hội viên với sự kiện nội bộ hoặc số chỗ âm")]
    public void FN050_01_TC13_EventRegistration_Create_InvalidContext_Throws()
    {
        var evt = OpenEvent();
        var members = OpenEvent(visibility: ContentVisibility.MEMBERS_ONLY);

        Assert.Throws<ArgumentException>(() => EventRegistration.Create(evt, Guid.Empty, Guid.NewGuid(), null, 0, T0));
        Assert.Throws<ArgumentException>(() => EventRegistration.Create(members, Guid.NewGuid(), Guid.NewGuid(), null, 0, T0));
        Assert.Throws<ArgumentException>(() => EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), Guid.Empty, 0, T0));
        Assert.Throws<ArgumentException>(() => EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), null, -1, T0));
        Assert.Throws<EventStateException>(() => EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), null, 0, evt.StartsAt));
    }

    [Fact(DisplayName = "FN-050-01-TC14: Đăng ký sự kiện có phí giữ chỗ tối đa 15 phút")]
    public void FN050_01_TC14_EventRegistration_Create_Paid_PendingPaymentHold()
    {
        var evt = OpenEvent(paid: true);
        var membership = Guid.NewGuid();

        var reg = EventRegistration.Create(OpenEvent(paid: true, visibility: ContentVisibility.MEMBERS_ONLY), Guid.NewGuid(), Guid.NewGuid(), membership, 0, T0);
        Assert.Equal(EventRegistrationStatus.PENDING_PAYMENT, reg.Status);
        Assert.Equal(membership, reg.MembershipId);
        Assert.Equal(T0.AddMinutes(15), reg.HoldExpiresAt);
        Assert.Equal(evt.RegistrationClosesAt, EventRegistration.HoldDeadline(evt, evt.RegistrationClosesAt!.Value.AddMinutes(-5)));
    }

    [Fact(DisplayName = "FN-050-01-TC15: Xác nhận thanh toán đúng hóa đơn, lặp lại và sai hóa đơn")]
    public void FN050_01_TC15_EventRegistration_ConfirmVerifiedPayment_Rules()
    {
        var evt = OpenEvent(paid: true, capacity: 1);
        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), null, 0, T0);
        var invoice = Guid.NewGuid();

        Assert.Throws<EventStateException>(() => reg.ConfirmVerifiedPayment(evt, invoice, 1));
        reg.RecordInvoice(invoice);
        Assert.Throws<EventStateException>(() => reg.ConfirmVerifiedPayment(evt, invoice, 2));
        reg.ConfirmVerifiedPayment(evt, invoice, 1);
        Assert.Equal(EventRegistrationStatus.CONFIRMED, reg.Status);
        reg.ConfirmVerifiedPayment(evt, invoice, 1);
        reg.RecordInvoice(invoice);
        Assert.Throws<EventStateException>(() => reg.RecordInvoice(Guid.NewGuid()));
        Assert.Throws<EventStateException>(() => reg.ConfirmVerifiedPayment(OpenEvent(), invoice, 1));
    }

    [Fact(DisplayName = "FN-050-01-TC16: Hủy giữ chỗ khi thanh toán thất bại")]
    public void FN050_01_TC16_EventRegistration_CancelFailedPayment()
    {
        var evt = OpenEvent(paid: true);
        var reg = EventRegistration.Create(evt, Guid.NewGuid(), Guid.NewGuid(), null, 0, T0);

        reg.CancelFailedPayment(T0.AddMinutes(20));
        Assert.Equal(EventRegistrationStatus.CANCELLED, reg.Status);
        reg.CancelFailedPayment(T0.AddMinutes(21));
        Assert.Equal(T0.AddMinutes(20), reg.CancelledAt);
        var free = EventRegistration.Create(OpenEvent(), Guid.NewGuid(), Guid.NewGuid(), null, 0, T0);
        Assert.Throws<EventStateException>(() => free.CancelFailedPayment(T0));
    }

    // ---------- FN-047-03 Tham gia khảo sát ----------

    [Fact(DisplayName = "FN-047-03-TC06: Quyền tham gia khảo sát theo vai trò")]
    public void FN047_03_TC06_SurveyAccess_EnsureParticipant_RoleMatrix()
    {
        var tenant = Guid.NewGuid();
        SurveyAccess Access(Actor a) => new(a, new NoMembership());

        Assert.Throws<UnauthenticatedException>(() => Access(new Actor { IsAuthenticated = false, TenantId = tenant }).EnsureParticipant(tenant));
        Assert.Throws<ForbiddenException>(() => Access(new Actor { TenantId = Guid.NewGuid() }).EnsureParticipant(tenant));
        Assert.Throws<ForbiddenException>(() => Access(new Actor { TenantId = tenant, CompanyId = null }).EnsureParticipant(tenant));
        Assert.Throws<ForbiddenException>(() => Access(new Actor { TenantId = tenant, Role = "CUSTOM" }).EnsureParticipant(tenant));
        Access(new Actor { TenantId = tenant, Role = "CUSTOM", Permissions = new HashSet<string> { CommunityPermissions.SURVEY_RESPOND } }).EnsureParticipant(tenant);
        Access(new Actor { TenantId = tenant, Role = "ASSOCIATION_ADMIN", Permissions = new HashSet<string> { CommunityPermissions.SURVEY_RESPOND } }).EnsureParticipant(tenant);
        Assert.Throws<ForbiddenException>(() => Access(new Actor { TenantId = tenant, Role = "ASSOCIATION_ADMIN" }).EnsureParticipant(tenant));
        Assert.Throws<ForbiddenException>(() => Access(new Actor { TenantId = tenant, Role = "SUPER_ADMIN" }).EnsureParticipant(tenant));
        Assert.Throws<UnauthenticatedException>(() => Access(new Actor { AccountId = null, TenantId = tenant }).EnsureParticipant(tenant));
        Assert.Throws<ForbiddenException>(() => Access(new Actor { TenantId = tenant }).EnsureParticipant(Guid.Empty));
    }

    [Fact(DisplayName = "FN-047-03-TC07: Nhận trả lời trước giờ mở, khi DRAFT và khi không giới hạn thời gian")]
    public void FN047_03_TC07_Survey_AcceptsResponses_Boundaries()
    {
        var timed = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Khao sat", null, false, T0.AddHours(1), T0.AddHours(2),
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)], [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)], T0);
        Assert.False(timed.AcceptsResponses(T0.AddHours(1)));
        timed.Open(T0);
        Assert.False(timed.AcceptsResponses(T0.AddMinutes(30)));
        Assert.True(timed.AcceptsResponses(T0.AddHours(1)));

        var open = Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "Khao sat mo", null, false, null, null,
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)], [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)], T0);
        open.Open(T0);
        Assert.True(open.AcceptsResponses(T0.AddYears(1)));
    }

    // ---------- FN-047-01 / FN-047-02 Khảo sát ----------

    [Fact(DisplayName = "FN-047-01-TC03: Khảo sát có thời gian đảo ngược hoặc đối tượng trùng")]
    public void FN047_01_TC03_Survey_Update_InvalidConfiguration_Throws()
    {
        var all = new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null);
        var package = new SurveyAudienceInput(SurveyAudienceType.MEMBERSHIP_PACKAGE, Guid.NewGuid());
        SurveyQuestionInput[] q = [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)];

        Assert.Throws<ArgumentException>(() => Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "KS", null, false, T0.AddHours(2), T0.AddHours(1), [all], q, T0));
        Assert.Throws<ArgumentException>(() => Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "KS", null, false, null, null, [all, package], q, T0));
        Assert.Throws<ArgumentException>(() => Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "KS", null, false, null, null, [package, package], q, T0));
        Assert.Throws<InputValidationException>(() => Survey.Create(Guid.NewGuid(), Guid.NewGuid(), new string('t', 251), null, false, null, null, [all], q, T0));
    }

    [Fact(DisplayName = "FN-047-02-TC05: Đóng khảo sát DRAFT, hủy khảo sát đã đóng và hủy bản nháp")]
    public void FN047_02_TC05_Survey_CloseAndCancel_Transitions()
    {
        Survey New() => Survey.Create(Guid.NewGuid(), Guid.NewGuid(), "KS", null, false, null, T0.AddDays(2),
            [new SurveyAudienceInput(SurveyAudienceType.ALL_MEMBERS, null)], [new SurveyQuestionInput("Danh gia", SurveyQuestionType.RATING, true)], T0);

        var draft = New();
        Assert.Throws<SurveyStateException>(() => draft.Close(T0));
        draft.Cancel();
        Assert.Equal(SurveyStatus.CANCELLED, draft.Status);

        var closed = New(); closed.Open(T0); closed.Close(T0.AddDays(3));
        Assert.Equal(T0.AddDays(2), closed.ClosesAt);
        Assert.Throws<SurveyStateException>(() => closed.Cancel());
        Assert.Throws<SurveyStateException>(() => closed.Open(T0));
    }

    // ---------- FN-049 Vòng đời sự kiện ----------

    [Fact(DisplayName = "FN-049-01-TC05: Sự kiện có URL trực tuyến sai, khoảng đăng ký ngược hoặc phạm vi hiển thị lạ")]
    public void FN049_01_TC05_Event_Create_InvalidUrlOrWindow_Throws()
    {
        string Code(EventConfiguration c) => Assert.Throws<InputValidationException>(() => Event.Create(Guid.NewGuid(), Guid.NewGuid(), c, T0)).Code;
        var ok = new EventConfiguration("Hoi thao", T0.AddDays(2), T0.AddDays(2).AddHours(2), ContentVisibility.PUBLIC, false, 20,
            T0.AddDays(1), T0.AddDays(1).AddHours(1), OnlineUrl: "https://meet.bizconnect.vn/abc");

        Event.Create(Guid.NewGuid(), Guid.NewGuid(), ok, T0);
        Assert.Equal("EVENT_URL_INVALID", Code(ok with { OnlineUrl = "ftp://files.bizconnect.vn" }));
        Assert.Equal("EVENT_URL_INVALID", Code(ok with { OnlineUrl = "https://user:pw@meet.bizconnect.vn" }));
        Assert.Equal("EVENT_TIME_INVALID", Code(ok with { RegistrationOpensAt = T0.AddDays(1).AddHours(2) }));
        Assert.Equal("EVENT_VISIBILITY_INVALID", Code(ok with { Visibility = (ContentVisibility)9 }));
        Assert.Throws<ArgumentException>(() => Event.Create(Guid.Empty, Guid.NewGuid(), ok, T0));
    }

    [Fact(DisplayName = "FN-049-02-TC05: Công bố thiếu địa điểm, mở đăng ký sau giờ bắt đầu")]
    public void FN049_02_TC05_Event_Transition_PublishAndOpenGuards()
    {
        var noPlace = Event.Create(Guid.NewGuid(), Guid.NewGuid(), new EventConfiguration("Hoi thao", T0.AddDays(2), T0.AddDays(2).AddHours(2)), T0);
        Assert.Equal("EVENT_LOCATION_REQUIRED", Assert.Throws<InputValidationException>(() => noPlace.Transition("publish", T0)).Code);

        var evt = Event.Create(Guid.NewGuid(), Guid.NewGuid(), new EventConfiguration("Hoi thao", T0.AddHours(2), T0.AddHours(4), VenueName: "Hoi truong"), T0);
        evt.Transition("publish", T0);
        Assert.Throws<EventStateException>(() => evt.Transition("open", T0.AddHours(2)));
        Assert.Throws<EventStateException>(() => evt.Update(new EventConfiguration("Doi ten", T0.AddHours(2), T0.AddHours(4)), T0));
        Assert.Throws<EventStateException>(() => evt.Transition("unknown", T0));
    }

    [Fact(DisplayName = "FN-049-03-TC03: Hoàn tất trước giờ kết thúc và hủy sự kiện đang mở đăng ký")]
    public void FN049_03_TC03_Event_Transition_CompleteAndCancel()
    {
        var evt = OpenEvent();
        evt.Transition("close", T0);
        Assert.Throws<EventStateException>(() => evt.Transition("complete", evt.EndsAt.AddSeconds(-1)));
        evt.Transition("complete", evt.EndsAt);
        Assert.Equal(EventStatus.COMPLETED, evt.Status);
        Assert.Throws<EventStateException>(() => evt.Transition("cancel", evt.EndsAt));
        Assert.Throws<EventStateException>(() => evt.EnsureCanCancelRegistration(T0));

        var open = OpenEvent();
        open.Transition("cancel", T0);
        Assert.Equal(EventStatus.CANCELLED, open.Status);
        open.EnsureCanCancelRegistration(T0.AddDays(1)); // sự kiện đã hủy: người đăng ký vẫn được hủy chỗ của mình
    }

    // ---------- FN-045 Tin tức ----------

    [Fact(DisplayName = "FN-045-01-TC05: Version không hợp lệ khi sửa tin")]
    public void FN045_01_TC05_Article_EnsureVersion_NonPositive_Throws()
    {
        var article = Article.Create(Guid.NewGuid(), Guid.NewGuid(), "Tieu de", null, "Noi dung", ContentVisibility.PUBLIC, [], T0);
        Assert.Throws<ContentStateException>(() => article.EnsureVersion(0));
        Assert.Throws<ContentStateException>(() => article.EnsureVersion(-1));
        Assert.Throws<ContentStateException>(() => article.EnsureVersion(article.Version + 1));
    }

    [Fact(DisplayName = "FN-045-01-TC06: Sửa tin đúng version đã lưu")]
    public void FN045_01_TC06_Article_EnsureVersion_Matching_Passes()
    {
        var article = Article.Create(Guid.NewGuid(), Guid.NewGuid(), "Tieu de", null, "Noi dung", ContentVisibility.PUBLIC, [], T0);
        // Version là concurrency token do EF Core tăng khi lưu; giả lập bản ghi đã lưu 3 lần.
        typeof(Article).GetProperty(nameof(Article.Version))!.SetValue(article, 3L);

        var ex = Record.Exception(() => article.EnsureVersion(3));
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-045-02-TC08: Xuất bản lùi thời gian, khôi phục bài đang PUBLISHED")]
    public void FN045_02_TC08_Article_PublishRestore_InvalidTransitions_Throws()
    {
        var article = Article.Create(Guid.NewGuid(), Guid.NewGuid(), "Tieu de", null, "Noi dung", ContentVisibility.PUBLIC, [], T0);
        Assert.Throws<ArgumentException>(() => article.Publish(T0.AddMinutes(-1)));
        Assert.Throws<ContentStateException>(() => article.Restore(T0.AddMinutes(1)));

        article.Publish(T0.AddMinutes(1));
        Assert.Throws<ContentStateException>(() => article.Publish(T0.AddMinutes(2)));
        Assert.Throws<ContentStateException>(() => article.Restore(T0.AddMinutes(2)));
        Assert.Throws<ArgumentException>(() => article.Archive(T0));
        article.Archive(T0.AddMinutes(3));
        Assert.Throws<ContentStateException>(() => article.Restore(T0.AddMinutes(2)));
    }

    // ---------- UT-CHUNG: kiểm tra quyền nội dung dùng chung ----------

    [Fact(DisplayName = "UT-CE-005-TC03: Quyền nội dung của tenant theo vai trò và scope")]
    public void UT_CE_005_TC03_CommunityAccessAuthorizer_RoleMatrix()
    {
        var tenant = Guid.NewGuid();
        void Ensure(Actor a, string p) => new CommunityAccessAuthorizer(a).EnsureTenantPermission(tenant, p);

        Ensure(new Actor { TenantId = tenant, Role = "ASSOCIATION_ADMIN", Scope = "TENANT" }, CommunityPermissions.CONTENT_MANAGE);
        Assert.Throws<UnauthenticatedException>(() => Ensure(new Actor { IsAuthenticated = false, TenantId = tenant }, CommunityPermissions.CONTENT_READ));
        Assert.Throws<ForbiddenException>(() => Ensure(new Actor { TenantId = tenant, Role = "ASSOCIATION_ADMIN" }, "UNKNOWN_PERMISSION"));
        Assert.Throws<ForbiddenException>(() => Ensure(new Actor
        {
            TenantId = tenant,
            Role = "CUSTOM",
            Scope = "COMPANY",
            Permissions = new HashSet<string> { CommunityPermissions.CONTENT_MANAGE }
        }, CommunityPermissions.CONTENT_MANAGE));
        Assert.Throws<ForbiddenException>(() => Ensure(new Actor { TenantId = tenant, Role = "BUSINESS_OWNER" }, CommunityPermissions.CONTENT_MANAGE));
    }
}
