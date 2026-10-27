using System.Linq.Expressions;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

// Verification cases with isolated ports. No PostgreSQL or real service is accessed.
public sealed class CompanyVerificationTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-10-26T03:00:00Z");
    private const string Certificate = "BUSINESS_REGISTRATION_CERTIFICATE";

    [Fact]
    public async Task EachRoundAcceptsOneFilePerType_WhileSubmittedEvidenceRemainsInHistory()
    {
        var s = new Scenario();
        var view = await s.Service.CreateChangeRequestAsync(s.Company.CompanyId,
            new ChangeRequestInput {Reason="Cập nhật tên pháp lý doanh nghiệp", LegalName="New legal name"}, default);
        var id=view.Case.CaseId;
        await s.UploadAsync(id);
        Assert.Equal("DOCUMENT_TYPE_ALREADY_UPLOADED",(await Assert.ThrowsAsync<BusinessException>(()=>s.UploadAsync(id))).Code);
        Assert.DoesNotContain((await s.Service.GetAsync(id,default)).UploadableDocuments,x=>x.Code==Certificate);
        var draft=s.Store.Entities.OfType<CompanyVerificationDocument>().Single();
        await s.Service.DeleteDocumentAsync(s.Company.CompanyId,id,draft.DocumentId,new VersionCommand {Version=s.V(id)},default);
        await s.UploadAsync(id);
        await s.Service.SubmitAsync(s.Company.CompanyId,id,new VersionCommand {Version=s.V(id)},default);
        // Simulate the established return-to-owner state; preserve all submitted evidence.
        var item=s.Store.Entities.OfType<CompanyVerificationCase>().Single();
        item.Status=VerificationCaseStatus.AWAITING_OWNER;
        s.Clock.Advance(TimeSpan.FromMinutes(1));
        await s.UploadAsync(id);
        Assert.Equal(2,s.Store.Entities.OfType<CompanyVerificationDocument>().Count());
        Assert.Equal("DOCUMENT_TYPE_ALREADY_UPLOADED",(await Assert.ThrowsAsync<BusinessException>(()=>s.UploadAsync(id))).Code);
    }

    [Theory][InlineData("1901234567")][InlineData("+84901234567")][InlineData("090-123-4567")]
    public async Task ChangeRequestStillAppliesThePhoneRule(string phone)
    {
        var s = new Scenario();
        var error = await Assert.ThrowsAsync<BusinessException>(() => s.Service.CreateChangeRequestAsync(s.Company.CompanyId,
            new ChangeRequestInput { Reason = "Đổi số điện thoại liên hệ", Phone = phone }, default));
        Assert.Equal("COMPANY_PHONE_INVALID", error.Code);
        Assert.Empty(s.Store.Entities.OfType<CompanyVerificationCase>());
    }

    [Fact]
    public async Task UnchangedValuesAreNotAProposal_AndOnlyOneChangeRequestIsOpen()
    {
        var s = new Scenario();
        Assert.Equal("CHANGE_REQUEST_EMPTY", (await Assert.ThrowsAsync<BusinessException>(() => s.Service.CreateChangeRequestAsync(s.Company.CompanyId,
            new ChangeRequestInput { Reason = "Không có gì thay đổi", DisplayName = s.Company.DisplayName, Email = "  " }, default))).Code);
        var view = await s.Service.CreateChangeRequestAsync(s.Company.CompanyId,
            new ChangeRequestInput { Reason = "Đổi tên hiển thị mới", DisplayName = "Tên mới", Email = s.Company.Email }, default);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, view.Case.Status);
        Assert.Equal("Tên mới", view.Case.ProposedDisplayName);
        Assert.Null(view.Case.ProposedEmail);
        Assert.Equal("Business", s.Company.DisplayName); // Nothing changes before the platform approves.
        Assert.Equal("VERIFICATION_CASE_ALREADY_OPEN", (await Assert.ThrowsAsync<BusinessException>(() => s.Service.CreateChangeRequestAsync(
            s.Company.CompanyId, new ChangeRequestInput { Reason = "Một yêu cầu khác", Address = "Địa chỉ khác hẳn" }, default))).Code);
    }

    [Fact]
    public async Task LegalIdentityChangeNeedsADocument_AndADuplicateTaxIdIsRefused()
    {
        var s = new Scenario();
        s.Store.Add(new Company { CompanyId = Guid.NewGuid(), TaxId = "0999999999", LegalName = "Other", DisplayName = "Other", Status = CompanyStatus.ACTIVE });
        Assert.Equal("COMPANY_TAX_ID_IN_USE", (await Assert.ThrowsAsync<BusinessException>(() => s.Service.CreateChangeRequestAsync(s.Company.CompanyId,
            new ChangeRequestInput { Reason = "Sửa mã số thuế nhập sai", TaxId = "0999999999" }, default))).Code);
        var view = await s.Service.CreateChangeRequestAsync(s.Company.CompanyId,
            new ChangeRequestInput { Reason = "Sửa mã số thuế nhập sai", TaxId = "0111111111" }, default);
        Assert.Equal("LEGAL_CHANGE_DOCUMENT_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() =>
            s.Service.SubmitAsync(s.Company.CompanyId, view.Case.CaseId, new VersionCommand { Version = s.V(view.Case.CaseId) }, default))).Code);
        await s.UploadAsync(view.Case.CaseId);
        var submitted = await s.Service.SubmitAsync(s.Company.CompanyId, view.Case.CaseId, new VersionCommand { Version = s.V(view.Case.CaseId) }, default);
        Assert.Equal(VerificationCaseStatus.SUBMITTED, submitted.Case.Status);
        Assert.True(submitted.Documents.Single().Submitted);
    }

    [Fact]
    public async Task ApprovalAppliesTheValues_RecordsHistory_AndTellsTheOwner()
    {
        var s = new Scenario();
        var id = (await s.Service.CreateChangeRequestAsync(s.Company.CompanyId, new ChangeRequestInput { Reason = "Đổi tên và địa chỉ trụ sở",
            DisplayName = "Tên mới", Address = "Địa chỉ trụ sở mới" }, default)).Case.CaseId;
        await s.Service.SubmitAsync(s.Company.CompanyId, id, new VersionCommand { Version = s.V(id) }, default);
        var approved = await s.Service.ApproveAsync(id, new VerificationDecisionInput { Version = s.V(id) }, default);
        Assert.Equal(VerificationCaseStatus.APPROVED, approved.Case.Status);
        Assert.Equal("Tên mới", s.Company.DisplayName);
        Assert.Equal("Địa chỉ trụ sở mới", s.Company.Address);
        var history = s.Store.Entities.OfType<CompanyProfileChange>().OrderBy(x => x.Field).ToArray();
        Assert.Equal(new[] { "ADDRESS", "DISPLAY_NAME" }, history.Select(x => x.Field));
        Assert.All(history, x => { Assert.Equal(ProfileChangeSource.CASE_APPROVED, x.Source); Assert.Equal(id, x.CaseId); });
        Assert.Equal("Business", history.Single(x => x.Field == "DISPLAY_NAME").OldValue);
        Assert.Contains(s.Store.Entities.OfType<OutboxMessage>(), x => x.EventType == MembershipNotifications.VerificationUpdated && x.Payload.Contains("APPROVED"));
    }

    [Fact]
    public async Task RejectionKeepsTheValues_AndTheOwnerCanCancelOnlyTheirOwnRequest()
    {
        var s = new Scenario();
        var id = (await s.Service.CreateChangeRequestAsync(s.Company.CompanyId, new ChangeRequestInput { Reason = "Đổi email liên hệ",
            Email = "new@example.test" }, default)).Case.CaseId;
        await s.Service.SubmitAsync(s.Company.CompanyId, id, new VersionCommand { Version = s.V(id) }, default);
        Assert.Equal("VERIFICATION_REASON_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() =>
            s.Service.RejectAsync(id, new VerificationDecisionInput { Version = s.V(id) }, default))).Code);
        await s.Service.RejectAsync(id, new VerificationDecisionInput { Version = s.V(id), Reason = "Email không thuộc doanh nghiệp" }, default);
        Assert.Equal("business@example.test", s.Company.Email);
        Assert.Empty(s.Store.Entities.OfType<CompanyProfileChange>());

        var reverification = await s.Service.OpenReverificationAsync(s.Company.CompanyId, s.Reverify(VerificationSeverity.NOTICE), default);
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Assert.ThrowsAsync<BusinessException>(() =>
            s.Service.CancelAsync(s.Company.CompanyId, reverification.Case.CaseId, new VersionCommand { Version = s.V(reverification.Case.CaseId) }, default))).Code);
    }

    [Fact]
    public async Task BeforeTheDecision_TheOwnerCanRecallToEditAndResend_OrCancel()
    {
        var s = new Scenario();
        var id = (await s.Service.CreateChangeRequestAsync(s.Company.CompanyId, new ChangeRequestInput { Reason = "Đổi email liên hệ",
            Email = "new@example.test" }, default)).Case.CaseId;
        await s.Service.SubmitAsync(s.Company.CompanyId, id, new VersionCommand { Version = s.V(id) }, default);
        // A submitted request cannot be edited in place; the owner recalls it to a draft first.
        Assert.Equal("VERIFICATION_CASE_NOT_EDITABLE", (await Assert.ThrowsAsync<BusinessException>(() => s.Service.UpdateChangeRequestAsync(
            s.Company.CompanyId, id, new ChangeRequestUpdateInput { Version = s.V(id), Reason = "Đổi email liên hệ", Email = "other@example.test" },
            default))).Code);
        var recalled = await s.Service.RecallAsync(s.Company.CompanyId, id, new VersionCommand { Version = s.V(id) }, default);
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, recalled.Case.Status);
        // Recalled by the owner, it can be sent again as it is (unlike a case the platform returned).
        await s.Service.SubmitAsync(s.Company.CompanyId, id, new VersionCommand { Version = s.V(id) }, default);
        await s.Service.RecallAsync(s.Company.CompanyId, id, new VersionCommand { Version = s.V(id) }, default);
        await s.Service.UpdateChangeRequestAsync(s.Company.CompanyId, id, new ChangeRequestUpdateInput { Version = s.V(id),
            Reason = "Đổi email liên hệ", Email = "other@example.test" }, default);
        var resent = await s.Service.SubmitAsync(s.Company.CompanyId, id, new VersionCommand { Version = s.V(id) }, default);
        Assert.Equal(("other@example.test", VerificationCaseStatus.SUBMITTED), (resent.Case.ProposedEmail, resent.Case.Status));
        // A draft cannot be recalled; a submitted request can still be cancelled.
        var cancelled = await s.Service.CancelAsync(s.Company.CompanyId, id, new VersionCommand { Version = s.V(id) }, default);
        Assert.Equal(VerificationCaseStatus.CANCELLED, cancelled.Case.Status);
        Assert.Equal("business@example.test", s.Company.Email);
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Assert.ThrowsAsync<BusinessException>(() =>
            s.Service.RecallAsync(s.Company.CompanyId, id, new VersionCommand { Version = s.V(id) }, default))).Code);
    }

    [Fact]
    public async Task SuspendingReverification_SuspendsThenRestoresOnApproval()
    {
        var s = new Scenario();
        var view = await s.Service.OpenReverificationAsync(s.Company.CompanyId, s.Reverify(VerificationSeverity.SUSPEND), default);
        Assert.Equal(CompanyStatus.SUSPENDED, s.Company.Status);
        Assert.True(view.Case.SuspendedByCase);
        Assert.Equal(Now.AddDays(14), view.Case.DueAt);
        // A suspended company cannot change values, but it can answer the reverification.
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Assert.ThrowsAsync<BusinessException>(() => s.Service.CreateChangeRequestAsync(s.Company.CompanyId,
            new ChangeRequestInput { Reason = "Đổi tên hiển thị mới", DisplayName = "Tên mới" }, default))).Code);
        Assert.Equal("REQUESTED_DOCUMENTS_MISSING", (await Assert.ThrowsAsync<BusinessException>(() =>
            s.Service.SubmitAsync(s.Company.CompanyId, view.Case.CaseId, new VersionCommand { Version = s.V(view.Case.CaseId) }, default))).Code);
        await s.UploadAsync(view.Case.CaseId);
        await s.Service.SubmitAsync(s.Company.CompanyId, view.Case.CaseId, new VersionCommand { Version = s.V(view.Case.CaseId) }, default);
        await s.Service.ApproveAsync(view.Case.CaseId, new VerificationDecisionInput { Version = s.V(view.Case.CaseId) }, default);
        Assert.Equal(CompanyStatus.ACTIVE, s.Company.Status);
    }

    [Fact]
    public async Task NoticeReverificationKeepsTheCompanyActive_UnlessTheRejectionSuspendsIt()
    {
        var s = new Scenario();
        var view = await s.Service.OpenReverificationAsync(s.Company.CompanyId, s.Reverify(VerificationSeverity.NOTICE), default);
        Assert.Equal(CompanyStatus.ACTIVE, s.Company.Status);
        await s.UploadAsync(view.Case.CaseId);
        await s.Service.SubmitAsync(s.Company.CompanyId, view.Case.CaseId, new VersionCommand { Version = s.V(view.Case.CaseId) }, default);
        await s.Service.RejectAsync(view.Case.CaseId, new VerificationDecisionInput { Version = s.V(view.Case.CaseId), Reason = "Giấy phép đã hết hiệu lực", Suspend = true }, default);
        Assert.Equal(CompanyStatus.SUSPENDED, s.Company.Status);
    }

    [Fact]
    public async Task WithdrawingASuspendingReverificationRestoresTheCompany()
    {
        var s = new Scenario();
        var view = await s.Service.OpenReverificationAsync(s.Company.CompanyId, s.Reverify(VerificationSeverity.SUSPEND), default);
        await s.Service.WithdrawAsync(view.Case.CaseId, new VerificationDecisionInput { Version = s.V(view.Case.CaseId), Reason = "Mở nhầm doanh nghiệp" }, default);
        Assert.Equal(CompanyStatus.ACTIVE, s.Company.Status);
        Assert.Equal(VerificationCaseStatus.CANCELLED, view.Case.Status);
    }

    [Fact]
    public async Task AlreadySuspendedCompanyIsNotRestoredByACaseThatDidNotSuspendIt()
    {
        var s = new Scenario();
        s.Company.Status = CompanyStatus.SUSPENDED;
        var view = await s.Service.OpenReverificationAsync(s.Company.CompanyId, s.Reverify(VerificationSeverity.SUSPEND), default);
        Assert.False(view.Case.SuspendedByCase);
        await s.Service.WithdrawAsync(view.Case.CaseId, new VerificationDecisionInput { Version = s.V(view.Case.CaseId), Reason = "Không còn cần thiết" }, default);
        Assert.Equal(CompanyStatus.SUSPENDED, s.Company.Status);
    }

    [Fact]
    public async Task AReturnedCaseNeedsASupplement_AndOverdueIsDerivedFromTheDueDate()
    {
        var s = new Scenario();
        var view = await s.Service.OpenReverificationAsync(s.Company.CompanyId, s.Reverify(VerificationSeverity.NOTICE), default);
        await s.UploadAsync(view.Case.CaseId);
        await s.Service.SubmitAsync(s.Company.CompanyId, view.Case.CaseId, new VersionCommand { Version = s.V(view.Case.CaseId) }, default);
        s.Clock.Advance(TimeSpan.FromMinutes(5));
        await s.Service.RequestMoreInfoAsync(view.Case.CaseId, new VerificationMoreInfoInput { Version = s.V(view.Case.CaseId), Reason = "Bản scan bị mờ", DueDays = 3 }, default);
        s.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal("VERIFICATION_SUPPLEMENT_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() =>
            s.Service.SubmitAsync(s.Company.CompanyId, view.Case.CaseId, new VersionCommand { Version = s.V(view.Case.CaseId) }, default))).Code);
        s.Clock.Advance(TimeSpan.FromDays(4));
        Assert.True((await s.Service.GetAsync(view.Case.CaseId, default)).Overdue);
        await s.UploadAsync(view.Case.CaseId);
        await s.Service.SubmitAsync(s.Company.CompanyId, view.Case.CaseId, new VersionCommand { Version = s.V(view.Case.CaseId) }, default);
        Assert.False((await s.Service.GetAsync(view.Case.CaseId, default)).Overdue);
    }

    [Fact]
    public async Task DecisionsFollowTheStateMachine()
    {
        var s = new Scenario();
        var id = (await s.Service.CreateChangeRequestAsync(s.Company.CompanyId, new ChangeRequestInput { Reason = "Đổi tên hiển thị mới",
            DisplayName = "Tên mới" }, default)).Case.CaseId;
        // Not submitted yet: the platform cannot decide.
        Assert.Equal("INVALID_VERIFICATION_TRANSITION", (await Assert.ThrowsAsync<BusinessException>(() =>
            s.Service.ApproveAsync(id, new VerificationDecisionInput { Version = s.V(id) }, default))).Code);
        Assert.False(CompanyVerificationRules.Transition(VerificationCaseStatus.APPROVED, VerificationCaseStatus.SUBMITTED));
        Assert.False(CompanyVerificationRules.Transition(VerificationCaseStatus.REJECTED, VerificationCaseStatus.APPROVED));
        Assert.True(CompanyVerificationRules.Transition(VerificationCaseStatus.UNDER_REVIEW, VerificationCaseStatus.AWAITING_OWNER));
        Assert.Equal("CONCURRENCY_CONFLICT", (await Assert.ThrowsAsync<BusinessException>(() =>
            s.Service.SubmitAsync(s.Company.CompanyId, id, new VersionCommand { Version = 7 }, default))).Code);
    }

    [Fact]
    public async Task FreeProfileEditsAreRecorded_AndANoOpLeavesNoHistory()
    {
        var s = new Scenario();
        var profiles = new CompanyProfileService(s.Store, s.Actor, s.Clock);
        await profiles.UpdateAsync(s.Company.CompanyId, new ProfileInput { Version = s.Company.Version, Description = s.Company.Description }, default);
        Assert.Empty(s.Store.Entities.OfType<CompanyProfileChange>());
        await profiles.UpdateAsync(s.Company.CompanyId, new ProfileInput { Version = s.Company.Version, Description = "Mô tả mới của doanh nghiệp" }, default);
        var change = Assert.Single(s.Store.Entities.OfType<CompanyProfileChange>());
        Assert.Equal(("DESCRIPTION", ProfileChangeSource.OWNER_EDIT), (change.Field, change.Source));
    }

    private sealed class Scenario
    {
        public MemoryStore Store { get; } = new();
        public Actor Actor { get; } = new();
        public Storage Storage { get; } = new();
        public Clock Clock { get; } = new(Now);
        public Company Company { get; } = new() { CompanyId = Guid.NewGuid(), TaxId = "0123456789", LegalName = "Legal", DisplayName = "Business",
            Email = "business@example.test", Phone = "0901234567", Address = "Registered address", FoundedDate = new DateOnly(2019, 1, 1),
            Description = "Business description", Status = CompanyStatus.ACTIVE, VerifiedAt = Now.AddYears(-1) };
        public CompanyVerificationService Service { get; }
        public Scenario()
        {
            Store.Add(Company);
            Store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = Certificate, Name = "Giấy chứng nhận đăng ký doanh nghiệp",
                IsRequired = true, Status = ActiveStatus.ACTIVE });
            var suspensions = new CompanySuspensionService(Store, Actor, Clock, new BillingInvoiceStatusHandler(Store, Clock, new NoBilling()));
            Service = new(Store, Actor, Clock, Storage, suspensions);
        }
        public long V(Guid caseId) => Store.Entities.OfType<CompanyVerificationCase>().Single(x => x.CaseId == caseId).Version;
        public ReverificationInput Reverify(VerificationSeverity severity) =>
            new() { Reason = "Giấy phép kinh doanh có dấu hiệu hết hạn", DocumentTypes = [Certificate], Severity = severity };
        public Task UploadAsync(Guid caseId) => Service.UploadAsync(Company.CompanyId, caseId, Store.Entities.OfType<CompanyVerificationCase>()
            .Single(x => x.CaseId == caseId).Version, Certificate, "giay-chung-nhan.pdf", "application/pdf", new MemoryStream([1]), default);
    }

    private sealed class Clock(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset now = start;
        public void Advance(TimeSpan by) => now += by;
        public override DateTimeOffset GetUtcNow() => now;
    }
    private sealed class Actor : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid companyId, CancellationToken ct) => Task.CompletedTask;
        public Task AssociationAsync(Guid tenantId, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class Storage : IDocumentStorage
    {
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) =>
            Task.FromResult(new StoredDocument($"{kind}-{id:N}-{Guid.NewGuid():N}.bin", contentType, new string('a', 64)));
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct) =>
            Task.FromResult(new DocumentDownload([1], "application/pdf", fileName));
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => Task.CompletedTask;
    }
    private sealed class NoBilling : IBillingMembershipFeeClient
    {
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct) => throw new NotSupportedException();
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class MemoryStore : ICompanyStore
    {
        public List<object> Entities { get; } = [];
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct) => operation();
        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct) => throw new NotSupportedException();
        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct) => throw new NotSupportedException();
        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page,
            int pageSize, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class =>
            Task.FromResult(Entities.OfType<T>().SingleOrDefault(predicate.Compile()));
        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class =>
            Task.FromResult<IReadOnlyList<T>>(Entities.OfType<T>().Where(predicate.Compile()).ToArray());
        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size,
            CancellationToken ct) where T : class => throw new NotSupportedException();
        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize,
            CancellationToken ct) => throw new NotSupportedException();
        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) => throw new NotSupportedException();
        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page,
            int pageSize, CancellationToken ct) => throw new NotSupportedException();
        public void Add<T>(T entity) where T : class => Entities.Add(entity);
        public void Remove<T>(T entity) where T : class => Entities.Remove(entity);
        // The database advances versions on save; the memory store mirrors that for modified versioned rows.
        public void Touch(IVersionedEntity entity) => touched.Add(entity);
        private readonly HashSet<IVersionedEntity> touched = [];
        public Task SaveAsync(CancellationToken ct) { foreach (var row in touched) row.Version++; touched.Clear(); return Task.CompletedTask; }
        public Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
    }
}
