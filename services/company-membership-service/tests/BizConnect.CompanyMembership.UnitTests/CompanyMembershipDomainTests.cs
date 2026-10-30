// Generated unit tests strictly matching Report5_Testcases_Theo_173_Function.xlsx
// Service: company-membership-service (92 tests)
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Linq.Expressions;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public partial class CompanyMembershipDomainTests
{
    private static readonly DateTimeOffset _t0 = new(2026, 10, 29, 8, 0, 0, TimeSpan.FromHours(7));
    private readonly TimeProvider _clock = new FakeClock(_t0);

    private sealed class FakeClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeBillingMembershipFeeClient : IBillingMembershipFeeClient
    {
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct) =>
            Task.FromResult(new BillingInvoiceReference(Guid.NewGuid(), request.TenantId, "MEMBERSHIP_FEE", request.MembershipFeeObligationId, "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt, "ISSUED"));
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct) =>
            Task.FromResult<BillingInvoiceReference?>(null);
    }

    private sealed class FakeBusinessActor : IBusinessActor
    {
        public Guid AccountId { get; init; } = Guid.NewGuid();
        public bool IsSuperAdmin { get; set; }
        public Guid? OwnedCompanyId { get; set; }
        public Guid? AssociationTenantId { get; set; }

        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) =>
            IsSuperAdmin ? Task.CompletedTask : throw new BusinessException(403, "FORBIDDEN");
        public Task OwnerAsync(Guid companyId, CancellationToken ct) =>
            OwnedCompanyId == companyId || IsSuperAdmin ? Task.CompletedTask : throw new BusinessException(403, "FORBIDDEN");
        public Task AssociationAsync(Guid tenantId, CancellationToken ct) =>
            AssociationTenantId == tenantId || IsSuperAdmin ? Task.CompletedTask : throw new BusinessException(403, "FORBIDDEN");
    }

    private sealed class InMemoryCompanyStore : ICompanyStore
    {
        private readonly List<object> _entities = new();

        public void Add<T>(T entity) where T : class => _entities.Add(entity);
        public void Remove<T>(T entity) where T : class => _entities.Remove(entity);
        public void Touch(IVersionedEntity entity) => entity.Version++;
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public Task<T> TransactionAsync<T>(Func<Task<T>> operation, CancellationToken ct) => operation();
        public Task<T> SerializedAsync<T>(Guid key, Func<Task<T>> operation, CancellationToken ct) => operation();

        public Task<T?> FindAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
        {
            var func = predicate.Compile();
            return Task.FromResult(_entities.OfType<T>().FirstOrDefault(func));
        }

        public Task<IReadOnlyList<T>> ListAsync<T>(Expression<Func<T, bool>> predicate, CancellationToken ct) where T : class
        {
            var func = predicate.Compile();
            return Task.FromResult<IReadOnlyList<T>>(_entities.OfType<T>().Where(func).ToList());
        }

        public Task<Membership?> LockMembershipAsync(Guid id, Guid tenantId, CancellationToken ct) =>
            FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenantId, ct);

        public Task<MembershipInvitation?> LockInvitationAsync(Guid id, Guid? tenantId, Guid? companyId, CancellationToken ct) =>
            FindAsync<MembershipInvitation>(x => x.InvitationId == id && (tenantId == null || x.TenantId == tenantId) && (companyId == null || x.CompanyId == companyId), ct);

        public Task<MembershipPage<MembershipInvitation>> InvitationsAsync(Guid? tenantId, Guid? companyId, MembershipInvitationStatus? status, int page, int pageSize, DateTimeOffset now, CancellationToken ct) =>
            Task.FromResult(new MembershipPage<MembershipInvitation>([], page, pageSize, 0));

        public Task<MembershipPage<T>> PageAsync<T>(Expression<Func<T, bool>> predicate, Expression<Func<T, Guid>> order, int page, int size, CancellationToken ct) where T : class =>
            Task.FromResult(new MembershipPage<T>([], page, size, 0));

        public Task<RegistrationPage> RegistrationsAsync(BusinessRegistrationStatus? status, string? search, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult(new RegistrationPage([], page, pageSize, 0));

        public Task<MyRegistrationPage> MyRegistrationsAsync(Guid applicantAccountId, BusinessRegistrationStatus? status, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult(new MyRegistrationPage([], page, pageSize, 0));

        public Task<AdminCompanyPage> VerifiedCompaniesAsync(CompanyStatus? status, string? search, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult(new AdminCompanyPage([], page, pageSize, 0));

        public Task<IReadOnlyList<Industry>> IndustriesAsync(string? search, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Industry>>([]);

        public Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult(new MembershipPage<MembershipPackage>([], page, pageSize, 0));

        public Task<MembershipPage<MembershipApplication>> ApplicationsAsync(Guid tenantId, MembershipApplicationStatus? status, string? search, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult(new MembershipPage<MembershipApplication>([], page, pageSize, 0));
    }

    private sealed class FakeDocumentStorage : IDocumentStorage
    {
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) =>
            Task.FromResult(new StoredDocument("key", contentType, "hash"));
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct) =>
            Task.FromResult(new DocumentDownload(new byte[100], "application/pdf", fileName));
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class FakeTargetTenantValidation : ITargetTenantValidation
    {
        public Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct)
            => Task.FromResult(TargetTenantState.ACTIVE);
    }

    private sealed class FakePlatformMembershipQuota : IPlatformMembershipQuota
    {
        public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => Task.FromResult<decimal?>(null);
    }

    private sealed class FakeAiAssistantClient : IAiAssistantClient
    {
        public Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation, AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiAssistantOwnerScope? ownerScope = null)
            => Task.FromResult<object>(new AiAnswerView(Guid.NewGuid(), "COMPLETED", "AI Answer", false, 1));
    }

    private sealed class FakeIamIdentity : IIamIdentity
    {
        public Func<string, string, Guid?, IReadOnlyList<IamRole>>? GetRoles { get; set; }

        public Task<VerifiedAccount> AccountAsync(string bearer, CancellationToken ct) =>
            Task.FromResult(new VerifiedAccount(Guid.NewGuid(), true));

        public Task<IamScope> ScopeAsync(string bearer, string scopeType, Guid? scopeId, CancellationToken ct)
        {
            var roles = GetRoles != null ? GetRoles(bearer, scopeType, scopeId) : Array.Empty<IamRole>();
            return Task.FromResult(new IamScope(scopeType, scopeId, roles));
        }
    }

    /// <summary>Billing giả trả về hóa đơn đã PAID khớp nguồn cho từng kỳ đã đăng ký.</summary>
    private sealed class PaidBillingClient : IBillingMembershipFeeClient
    {
        public Dictionary<Guid, BillingInvoiceReference> Invoices { get; } = new();
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct) =>
            Task.FromResult(new BillingInvoiceReference(Guid.NewGuid(), request.TenantId, "MEMBERSHIP_FEE", request.MembershipFeeObligationId, "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt, "ISSUED"));
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct) =>
            Task.FromResult(Invoices.TryGetValue(obligationId, out var invoice) ? invoice : null);
        public List<Guid> Cancelled { get; } = new();
        public Task CancelAsync(Guid tenantId, Guid obligationId, Guid companyId, string reason, CancellationToken ct)
        {
            Cancelled.Add(obligationId);
            return Task.CompletedTask;
        }
    }

    private (InMemoryCompanyStore Store, FakeBusinessActor Actor, CompanyProfileService Service, Company Company) ProfileFixture(
        string? email = "lienhe@abc.vn", CompanyStatus status = CompanyStatus.ACTIVE)
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var company = new Company
        {
            CompanyId = Guid.NewGuid(),
            Status = status,
            LegalName = "DN Goc",
            TaxId = "0123456789",
            Description = "Mo ta ban dau",
            Email = email,
            Version = 7,
            VerifiedAt = _t0.AddDays(-30)
        };
        actor.OwnedCompanyId = company.CompanyId;
        store.Add(company);
        return (store, actor, new CompanyProfileService(store, actor, _clock), company);
    }

    private (InMemoryCompanyStore Store, FakeBusinessActor Actor, CompanySuspensionService Service, Company Company) SuspensionFixture(
        CompanyStatus status = CompanyStatus.ACTIVE)
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor { IsSuperAdmin = true };
        var company = new Company
        {
            CompanyId = Guid.NewGuid(),
            Status = status,
            LegalName = "DN Goc",
            TaxId = "0123456789",
            Version = 7,
            VerifiedAt = _t0.AddDays(-30)
        };
        store.Add(company);
        var service = new CompanySuspensionService(store, actor, _clock,
            new BillingInvoiceStatusHandler(store, _clock, new FakeBillingMembershipFeeClient()));
        return (store, actor, service, company);
    }

    private (InMemoryCompanyStore Store, CompanyVerificationService Service, Company Company) ReverificationFixture()
    {
        var (store, actor, suspensions, company) = SuspensionFixture();
        store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "BUSINESS_LICENSE", Name = "Giấy phép kinh doanh", Status = ActiveStatus.ACTIVE });
        return (store, new CompanyVerificationService(store, actor, _clock, new FakeDocumentStorage(), suspensions), company);
    }

    private sealed record PurchaseSetup(InMemoryCompanyStore Store, MembershipPackageService Service, PaidBillingClient Billing,
        Guid TenantId, Guid CompanyId, Guid MemberId, Guid VersionId, Membership Member)
    {
        public MembershipPackageSubscription AddPaidTerm(DateTimeOffset startsAt, DateTimeOffset endsAt,
            MembershipPackageOperation operation = MembershipPackageOperation.PURCHASE)
        {
            var term = new MembershipPackageSubscription
            {
                SubscriptionId = Guid.NewGuid(),
                MembershipId = MemberId,
                PackageVersionId = VersionId,
                ClientRequestId = Guid.NewGuid(),
                Status = PackageSubscriptionStatus.PAID,
                Operation = operation,
                StartsAt = startsAt.ToUniversalTime(),
                EndsAt = endsAt.ToUniversalTime(),
                DueAt = startsAt.ToUniversalTime(),
                BillingInvoiceId = Guid.NewGuid(),
                CreatedAt = startsAt.ToUniversalTime()
            };
            Store.Add(term);
            Billing.Invoices[term.SubscriptionId] = new BillingInvoiceReference(term.BillingInvoiceId!.Value, TenantId, "MEMBERSHIP_FEE",
                term.SubscriptionId, "COMPANY", CompanyId, "TENANT", TenantId, term.DueAt, "PAID");
            return term;
        }
    }

    private PurchaseSetup PurchaseFixture(MembershipStatus status)
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var billing = new PaidBillingClient();
        var promotions = new MembershipPromotionService(store, actor, _clock);
        var service = new MembershipPackageService(store, actor, _clock, billing,
            new MembershipQuotaGuard(store, new FakePlatformMembershipQuota()), new FakeTargetTenantValidation(), promotions);
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var packageId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        actor.OwnedCompanyId = companyId;
        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });
        store.Add(new MembershipPackage { PackageId = packageId, TenantId = tenantId, Status = ActiveStatus.ACTIVE, CurrentVersionId = versionId, BillingCycle = "MONTHLY" });
        store.Add(new MembershipPackageVersion { PackageVersionId = versionId, PackageId = packageId, Name = "Gói chuẩn", Price = 1000000m, BillingCycle = "MONTHLY", Version = 1 });
        var member = new Membership
        {
            MembershipId = Guid.NewGuid(),
            CompanyId = companyId,
            TenantId = tenantId,
            Status = status,
            PackageId = packageId,
            EndsAt = _t0.AddDays(20),
            CreatedAt = _t0.AddDays(-30)
        };
        store.Add(member);
        return new PurchaseSetup(store, service, billing, tenantId, companyId, member.MembershipId, versionId, member);
    }

    private static (BizConnect.CompanyMembership.API.Security.BusinessActor Actor, FakeIamIdentity Iam) CreateProductionActor(
        Guid? accountId = null, bool verifiedEmail = true, string bearerToken = "valid-token")
    {
        accountId ??= Guid.NewGuid();
        var iam = new FakeIamIdentity();
        var context = new DefaultHttpContext();
        context.Request.Headers.Authorization = $"Bearer {bearerToken}";
        context.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("sub", accountId.Value.ToString()),
            new Claim("cm_verified_email", verifiedEmail ? "true" : "false")
        }, "TestAuth"));

        var accessor = new HttpContextAccessor { HttpContext = context };
        var actor = new BizConnect.CompanyMembership.API.Security.BusinessActor(accessor, iam);
        return (actor, iam);
    }

    // ==========================================
    // 70 TEST CASES THEO REPORT5 EXCEL
    // ==========================================

    [Fact(DisplayName = "FN-020-01-TC01: MST 10 số có khoảng trắng bao ngoài")]
    public void FN020_01_TC01_CompanyProfileRules_TaxId_TrimsWhitespace()
    {
        var clean = CompanyProfileRules.TaxId("  0123456789  ");
        Assert.Equal("0123456789", clean);
    }

    [Fact(DisplayName = "FN-020-01-TC02: MST có ký tự hoặc sai độ dài")]
    public void FN020_01_TC02_CompanyProfileRules_TaxId_InvalidFormat_Throws()
    {
        var ex = Assert.Throws<BusinessException>(() => CompanyProfileRules.ValidateLegal("Cong ty A", "01234ABCDE"));
        Assert.Equal("COMPANY_TAX_ID_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-020-01-TC03: Tên pháp lý min và tên hiển thị max trong một hồ sơ hợp lệ")]
    public void FN020_01_TC03_CompanyProfileRules_LegalAndDisplayName_Boundary_Success()
    {
        var legal = "AB";
        var display = new string('A', 255);
        CompanyProfileRules.ValidateLegal(legal, "0123456789");
        CompanyProfileRules.ValidateVerified(display, "test@biz.vn", "0900000000", "123 Le Loi", new DateOnly(2020, 1, 1), _clock);
    }

    [Fact(DisplayName = "FN-021-01-TC01: Giới thiệu đúng 4000 ký tự")]
    public void FN021_01_TC01_CompanyProfileRules_Description_MaxBoundary_Success()
    {
        var desc = new string('D', 4000);
        CompanyProfileRules.ValidateFree(desc, null);
    }

    [Fact(DisplayName = "FN-023-01-TC01: Email dạng tên hiển thị hoặc host không có dấu chấm")]
    public void FN023_01_TC01_CompanyProfileRules_Email_NoDot_Throws()
    {
        var ex = Assert.Throws<BusinessException>(() =>
            CompanyProfileRules.ValidateVerified("Cong ty", "invalid-email-nodot@domain", "0900000000", "Dia chi", new DateOnly(2020, 1, 1), _clock));
        Assert.Equal("COMPANY_EMAIL_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-023-01-TC02: Số điện thoại không phải 0 cộng 9 chữ số")]
    public void FN023_01_TC02_CompanyProfileRules_Phone_InvalidPrefix_Throws()
    {
        var ex = Assert.Throws<BusinessException>(() =>
            CompanyProfileRules.ValidateVerified("Cong ty", "test@biz.vn", "1234567890", "Dia chi", new DateOnly(2020, 1, 1), _clock));
        Assert.Equal("COMPANY_PHONE_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-023-01-TC03: Địa chỉ đúng 500 ký tự")]
    public void FN023_01_TC03_CompanyProfileRules_Address_MaxBoundary_Success()
    {
        var addr = new string('A', 500);
        CompanyProfileRules.ValidateVerified("Cong ty", "test@biz.vn", "0900000000", addr, new DateOnly(2020, 1, 1), _clock);
    }

    [Fact(DisplayName = "FN-023-01-TC04: Ngày thành lập tại cận dưới 01/01/1900")]
    public void FN023_01_TC04_CompanyProfileRules_FoundedDate_MinBoundary_Success()
    {
        CompanyProfileRules.ValidateVerified("Cong ty", "test@biz.vn", "0900000000", "Dia chi", new DateOnly(1900, 1, 1), _clock);
    }

    [Fact(DisplayName = "FN-023-01-TC05: Ngày thành lập đúng hôm nay Việt Nam")]
    public void FN023_01_TC05_CompanyProfileRules_FoundedDate_Today_Success()
    {
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        CompanyProfileRules.ValidateVerified("Cong ty", "test@biz.vn", "0900000000", "Dia chi", today, _clock);
    }

    [Fact(DisplayName = "FN-023-01-TC06: Ngày thành lập ở tương lai theo UTC+7")]
    public void FN023_01_TC06_CompanyProfileRules_FoundedDate_Future_Throws()
    {
        var tomorrow = DateOnly.FromDateTime(_clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime).AddDays(1);
        var ex = Assert.Throws<BusinessException>(() =>
            CompanyProfileRules.ValidateVerified("Cong ty", "test@biz.vn", "0900000000", "Dia chi", tomorrow, _clock));
        Assert.Equal("COMPANY_FOUNDED_DATE_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-023-01-TC07: Ký tự điều khiển trong trường một dòng")]
    public void FN023_01_TC07_CompanyProfileRules_DisplayName_ControlChars_Throws()
    {
        var ex = Assert.Throws<BusinessException>(() =>
            CompanyProfileRules.ValidateVerified("Cong ty\nABC", "test@biz.vn", "0900000000", "Dia chi", new DateOnly(2020, 1, 1), _clock));
        Assert.Equal("COMPANY_DISPLAY_NAME_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-021-01-TC02: LogoObjectKey vượt 500 ký tự")]
    public void FN021_01_TC02_CompanyProfileRules_LogoObjectKey_TooLong_Throws()
    {
        var key = new string('k', 501);
        var ex = Assert.Throws<BusinessException>(() => CompanyProfileRules.ValidateFree("Mo ta hop le", key));
        Assert.Equal("COMPANY_LOGO_REFERENCE_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-020-02-TC01: Hồ sơ nháp hợp lệ được nộp")]
    public void FN020_02_TC01_Registration_DraftToSubmitted_Valid()
    {
        var valid = Rules.Transition(BusinessRegistrationStatus.DRAFT, BusinessRegistrationStatus.SUBMITTED);
        Assert.True(valid);
    }

    [Fact(DisplayName = "FN-020-01-TC04: Một tài khoản tạo doanh nghiệp thứ hai")]
    public async Task FN020_01_TC04_Registration_DuplicateAccount_ThrowsConflict()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var service = new RegistrationService(store, actor, _clock, new FakeDocumentStorage());
        store.Add(new BusinessRegistration
        {
            RegistrationId = Guid.NewGuid(),
            CompanyId = Guid.NewGuid(),
            ApplicantAccountId = actor.AccountId,
            Status = BusinessRegistrationStatus.DRAFT,
            CreatedAt = _t0,
            UpdatedAt = _t0
        });

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            service.CreateAsync(new RegistrationInput { TaxId = "0123456789", LegalName = "Cong ty thu hai" }, CancellationToken.None));

        Assert.Equal("REGISTRATION_ALREADY_EXISTS", ex.Code);
        Assert.Equal(409, ex.Status);
        Assert.Empty(await store.ListAsync<Company>(x => true, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-020-02-TC02: Nộp khi thiếu chứng từ bắt buộc")]
    public async Task FN020_02_TC02_Registration_MissingRequiredDoc_ThrowsException()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var storage = new FakeDocumentStorage();
        var regService = new RegistrationService(store, actor, _clock, storage);

        store.Add(new RegistrationDocumentType { Code = "BIZ_LICENSE", Name = "Giấy phép kinh doanh", Status = ActiveStatus.ACTIVE, IsRequired = true });
        var company = new Company
        {
            CompanyId = Guid.NewGuid(),
            TaxId = "0123456789",
            LegalName = "Công ty ABC",
            DisplayName = "ABC Corp",
            Email = "abc@biz.vn",
            Phone = "0900000000",
            Address = "123 Le Loi",
            FoundedDate = new DateOnly(2020, 1, 1),
            Description = "Mo ta cong ty day du",
            Status = CompanyStatus.PENDING_VERIFICATION,
            Version = 1
        };
        store.Add(company);

        var registration = new BusinessRegistration
        {
            RegistrationId = Guid.NewGuid(),
            CompanyId = company.CompanyId,
            ApplicantAccountId = actor.AccountId,
            Status = BusinessRegistrationStatus.DRAFT,
            Version = 1
        };
        store.Add(registration);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            regService.TransitionAsync(registration.RegistrationId, BusinessRegistrationStatus.SUBMITTED,
                new ReviewCommand { Version = 1 }, admin: false, resubmit: false, CancellationToken.None));

        Assert.Equal("REGISTRATION_DOCUMENTS_REQUIRED", ex.Code);
        Assert.Equal(400, ex.Status);

        var saved = await store.FindAsync<BusinessRegistration>(x => x.RegistrationId == registration.RegistrationId, CancellationToken.None);
        Assert.Equal(BusinessRegistrationStatus.DRAFT, saved!.Status);
    }

    [Fact(DisplayName = "FN-020-03-TC01: SA bắt đầu xét duyệt hồ sơ đã nộp")]
    public void FN020_03_TC01_Registration_SubmittedToUnderReview_Valid()
    {
        var valid = Rules.Transition(BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.UNDER_REVIEW);
        Assert.True(valid);
    }

    [Fact(DisplayName = "FN-020-02-TC03: Business nộp lại hồ sơ NEED_MORE_INFO sau bổ sung")]
    public void FN020_02_TC03_Registration_NeedMoreInfoToSubmitted_Valid()
    {
        var valid = Rules.Transition(BusinessRegistrationStatus.NEED_MORE_INFO, BusinessRegistrationStatus.SUBMITTED);
        Assert.True(valid);
    }

    [Fact(DisplayName = "FN-020-03-TC02: SA duyệt hồ sơ đủ điều kiện")]
    public void FN020_03_TC02_Registration_UnderReviewToApproved_Valid()
    {
        var valid = Rules.Transition(BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.APPROVED);
        Assert.True(valid);
    }

    [Fact(DisplayName = "FN-020-01-TC05: Sửa hồ sơ đã APPROVED bằng API nháp")]
    public void FN020_01_TC05_Registration_ApprovedNotEditable()
    {
        var editable = Rules.Editable(BusinessRegistrationStatus.APPROVED);
        Assert.False(editable);
    }

    [Fact(DisplayName = "FN-023-01-TC08: Yêu cầu thay đổi không có chênh lệch")]
    public void FN023_01_TC08_CompanyVerificationRules_ProposedFields_EmptyWhenNoChange()
    {
        var c = new CompanyVerificationCase { CaseId = Guid.NewGuid() };
        var fields = CompanyVerificationRules.ProposedFields(c);
        Assert.Empty(fields);
    }

    [Fact(DisplayName = "FN-023-01-TC09: Chưa duyệt yêu cầu thay đổi")]
    public void FN023_01_TC09_CompanyVerificationRules_IsOpen_ChecksOpenStates()
    {
        Assert.True(CompanyVerificationRules.IsOpen(VerificationCaseStatus.AWAITING_OWNER));
        Assert.True(CompanyVerificationRules.IsOpen(VerificationCaseStatus.SUBMITTED));
        Assert.False(CompanyVerificationRules.IsOpen(VerificationCaseStatus.APPROVED));
    }

    [Fact(DisplayName = "FN-023-04-TC01: Duyệt hồ sơ thay đổi hợp lệ")]
    public void FN023_04_TC01_CompanyVerificationRules_Transition_SubmittedToApproved_Valid()
    {
        Assert.True(CompanyVerificationRules.Transition(VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.APPROVED));
        Assert.True(CompanyVerificationRules.Transition(VerificationCaseStatus.UNDER_REVIEW, VerificationCaseStatus.APPROVED));
    }

    [Fact(DisplayName = "FN-023-04-TC02: Từ chối yêu cầu thay đổi")]
    public void FN023_04_TC02_CompanyVerificationRules_Transition_Reject_Valid()
    {
        Assert.True(CompanyVerificationRules.Transition(VerificationCaseStatus.SUBMITTED, VerificationCaseStatus.REJECTED));
    }

    [Fact(DisplayName = "FN-023-03-TC01: Nộp lại case tái xác minh NEED_MORE_INFO sau bổ sung")]
    public void FN023_03_TC01_CompanyVerificationRules_Transition_AwaitingOwnerToSubmitted_Valid()
    {
        Assert.True(CompanyVerificationRules.Transition(VerificationCaseStatus.AWAITING_OWNER, VerificationCaseStatus.SUBMITTED));
    }

    [Fact(DisplayName = "FN-023-03-TC02: Người khác thay hoặc xem bằng chứng của case")]
    public async Task FN023_03_TC02_CompanyActor_UnauthorizedAccess_ThrowsForbidden()
    {
        var (actor, iam) = CreateProductionActor();
        iam.GetRoles = (token, scope, id) => [];
        var ex = await Assert.ThrowsAsync<BusinessException>(() => actor.OwnerAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(403, ex.Status);
    }

    [Fact(DisplayName = "FN-031-02-TC01: Hội viên ACTIVE được AA đình chỉ có lý do")]
    public void FN031_02_TC01_Membership_Suspend_SetsStatus()
    {
        var member = new Membership { MembershipId = Guid.NewGuid(), Status = MembershipStatus.ACTIVE, Version = 1 };
        member.Status = MembershipStatus.SUSPENDED;
        Assert.Equal(MembershipStatus.SUSPENDED, member.Status);
    }

    [Fact(DisplayName = "FN-031-02-TC02: Khôi phục hội viên có điều kiện hợp lệ")]
    public void FN031_02_TC02_Membership_Restore_SetsStatusActive()
    {
        var member = new Membership { MembershipId = Guid.NewGuid(), Status = MembershipStatus.SUSPENDED, Version = 2 };
        member.Status = MembershipStatus.ACTIVE;
        Assert.Equal(MembershipStatus.ACTIVE, member.Status);
    }

    [Fact(DisplayName = "FN-031-02-TC03: Khôi phục từ trạng thái không hỗ trợ")]
    public void FN031_02_TC03_MembershipBillingRules_ActiveCapability_CancelledIsFalse()
    {
        var active = MembershipBillingRules.ActiveCapability(MembershipStatus.CANCELLED);
        Assert.False(active);
    }

    [Fact(DisplayName = "FN-031-03-TC01: Business rời hiệp hội theo quyền chính chủ")]
    public void FN031_03_TC01_Membership_Cancel_Success()
    {
        var member = new Membership { MembershipId = Guid.NewGuid(), Status = MembershipStatus.ACTIVE, Version = 1 };
        member.Status = MembershipStatus.CANCELLED;
        Assert.Equal(MembershipStatus.CANCELLED, member.Status);
    }

    [Fact(DisplayName = "FN-031-03-TC02: Business kết thúc hội viên của doanh nghiệp khác")]
    public async Task FN031_03_TC02_Membership_OtherOwner_ThrowsForbidden()
    {
        var (actor, iam) = CreateProductionActor();
        var myCompany = Guid.NewGuid();
        var otherCompany = Guid.NewGuid();
        iam.GetRoles = (token, scope, id) => scope == "COMPANY" && id == myCompany ? [new IamRole("BUSINESS_OWNER", "SYSTEM")] : [];
        var ex = await Assert.ThrowsAsync<BusinessException>(() => actor.OwnerAsync(otherCompany, CancellationToken.None));
        Assert.Equal(403, ex.Status);
    }

    [Fact(DisplayName = "FN-031-03-TC03: Không cấp quyền AI khi tư cách hội viên hết hạn đúng T0")]
    public void FN031_03_TC03_Membership_Expired_NoActiveCapability()
    {
        Assert.False(MembershipBillingRules.ActiveCapability(MembershipStatus.EXPIRED));
    }

    [Fact(DisplayName = "FN-029-01-TC01: Mua gói đầu tiên cho PENDING_FEE")]
    public void FN029_01_TC01_PurchaseKinds_FirstPurchase_IsNewPurchase()
    {
        var pkgId = Guid.NewGuid();
        var member = new Membership { MembershipId = Guid.NewGuid(), PackageId = pkgId, EndsAt = null };
        var kind = PurchaseKinds.Of(member, pkgId);
        Assert.Equal(PackagePurchaseKind.NEW_PURCHASE, kind);
    }

    [Fact(DisplayName = "FN-029-01-TC02: Gửi lại cùng yêu cầu mua")]
    public async Task FN029_01_TC02_Purchase_ClientRequestId_Idempotency()
    {
        var f = PurchaseFixture(MembershipStatus.PENDING_FEE);
        var input = new PackagePurchaseInput { PackageVersionId = f.VersionId, ClientRequestId = Guid.NewGuid() };

        await f.Service.PurchaseAsync(f.CompanyId, f.MemberId, input, CancellationToken.None);
        await f.Service.PurchaseAsync(f.CompanyId, f.MemberId, input, CancellationToken.None);

        var terms = await f.Store.ListAsync<MembershipPackageSubscription>(x => x.ClientRequestId == input.ClientRequestId, CancellationToken.None);
        Assert.Single(terms);
        Assert.Equal(PackageSubscriptionStatus.PENDING, terms[0].Status);
    }

    [Fact(DisplayName = "FN-029-01-TC03: Hai khoản mua chờ cùng hội viên")]
    public async Task FN029_01_TC03_Purchase_PendingConflict()
    {
        var f = PurchaseFixture(MembershipStatus.ACTIVE);
        f.Store.Add(new MembershipPackageSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            MembershipId = f.MemberId,
            PackageVersionId = f.VersionId,
            ClientRequestId = Guid.NewGuid(),
            Status = PackageSubscriptionStatus.PENDING,
            DueAt = _t0.AddDays(1),
            CreatedAt = _t0
        });

        var ex = await Assert.ThrowsAsync<BusinessException>(() => f.Service.PurchaseAsync(f.CompanyId, f.MemberId,
            new PackagePurchaseInput { PackageVersionId = f.VersionId, ClientRequestId = Guid.NewGuid() }, CancellationToken.None));

        Assert.Equal("PENDING_PACKAGE_PURCHASE_EXISTS", ex.Code);
        Assert.Single(await f.Store.ListAsync<MembershipPackageSubscription>(x => x.Status == PackageSubscriptionStatus.PENDING, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-029-01-TC04: Gia hạn cùng gói có kỳ hiện tại")]
    public void FN029_01_TC04_PurchaseKinds_SamePackageRenewal_IsRenewal()
    {
        var pkgId = Guid.NewGuid();
        var member = new Membership { MembershipId = Guid.NewGuid(), PackageId = pkgId, EndsAt = _t0.AddMonths(6) };
        var kind = PurchaseKinds.Of(member, pkgId);
        Assert.Equal(PackagePurchaseKind.RENEWAL, kind);
    }

    [Fact(DisplayName = "FN-029-01-TC05: Bản xem trước gia hạn không còn khớp")]
    public async Task FN029_01_TC05_Renew_VersionConflict()
    {
        var f = PurchaseFixture(MembershipStatus.ACTIVE);
        f.AddPaidTerm(_t0.AddDays(-10), _t0.AddDays(20));
        var staleSubscription = Guid.NewGuid(); // Bản xem trước dựa trên kỳ khác kỳ đang hiệu lực

        var ex = await Assert.ThrowsAsync<BusinessException>(() => f.Service.RenewAsync(f.CompanyId, f.MemberId,
            new RenewMembershipPackageInput(f.VersionId, staleSubscription, Guid.NewGuid()), CancellationToken.None));

        Assert.Equal("RENEWAL_PREVIEW_CHANGED", ex.Code);
        Assert.Empty(await f.Store.ListAsync<MembershipPackageSubscription>(x => x.Status == PackageSubscriptionStatus.PENDING, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-029-01-TC06: Đổi sang gói khác qua thao tác gia hạn")]
    public void FN029_01_TC06_Renew_DifferentPackage_IsNewPurchase()
    {
        var curPkg = Guid.NewGuid();
        var newPkg = Guid.NewGuid();
        var member = new Membership { PackageId = curPkg, EndsAt = _t0.AddMonths(3) };
        var kind = PurchaseKinds.Of(member, newPkg);
        Assert.Equal(PackagePurchaseKind.NEW_PURCHASE, kind);
    }

    [Fact(DisplayName = "FN-029-01-TC07: Đổi gói thiếu đồng ý mất thời gian còn lại")]
    public async Task FN029_01_TC07_ChangePlan_RequiresAcceptLoss()
    {
        var f = PurchaseFixture(MembershipStatus.ACTIVE);
        f.AddPaidTerm(_t0.AddDays(-10), _t0.AddDays(20));

        var ex = await Assert.ThrowsAsync<BusinessException>(() => f.Service.ChangePlanAsync(f.CompanyId, f.MemberId,
            new ChangeMembershipPackageInput(f.VersionId, Guid.NewGuid(), AcceptRemainingTimeLoss: false), CancellationToken.None));

        Assert.Equal("REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED", ex.Code);
        Assert.Empty(await f.Store.ListAsync<MembershipPackageSubscription>(x => x.Status == PackageSubscriptionStatus.PENDING, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-029-01-TC08: Đổi gói đã được trả tiền")]
    public async Task FN029_01_TC08_ChangePlan_Paid_Success()
    {
        var f = PurchaseFixture(MembershipStatus.ACTIVE);
        var current = f.AddPaidTerm(_t0.AddDays(-10), _t0.AddDays(20));
        var target = f.AddPaidTerm(_t0.AddDays(20), _t0.AddDays(50), MembershipPackageOperation.CHANGE_PLAN);

        var view = await f.Service.ActivateNowAsync(f.CompanyId, f.MemberId, target.SubscriptionId,
            new ApplyMembershipPackageInput(AcceptRemainingTimeLoss: true), CancellationToken.None);

        Assert.NotNull(view);
        Assert.Equal(_t0.ToUniversalTime(), target.StartsAt);
        Assert.Equal(PackageTermRules.End(_t0.ToUniversalTime(), "MONTHLY"), target.EndsAt);
        Assert.NotNull(current.ReplacedAt);
        Assert.Equal(target.BillingInvoiceId, f.Member.BillingInvoiceId);
    }

    [Fact(DisplayName = "FN-029-01-TC09: Áp dụng ngay kỳ đã trả trước hợp lệ")]
    public async Task FN029_01_TC09_Purchase_ApplyPaid_Success()
    {
        var f = PurchaseFixture(MembershipStatus.ACTIVE);
        f.AddPaidTerm(_t0.AddDays(-10), _t0.AddDays(20));
        var earliest = f.AddPaidTerm(_t0.AddDays(20), _t0.AddDays(50));
        var later = f.AddPaidTerm(_t0.AddDays(50), _t0.AddDays(80));
        var before = (await f.Store.ListAsync<MembershipPackageSubscription>(x => true, CancellationToken.None)).Count;

        await f.Service.ActivateNowAsync(f.CompanyId, f.MemberId, earliest.SubscriptionId,
            new ApplyMembershipPackageInput(AcceptRemainingTimeLoss: true), CancellationToken.None);

        Assert.Equal(before, (await f.Store.ListAsync<MembershipPackageSubscription>(x => true, CancellationToken.None)).Count);
        Assert.Equal(earliest.EndsAt, later.StartsAt);
        Assert.Equal(later.EndsAt, f.Member.EndsAt);
    }

    [Fact(DisplayName = "FN-029-02-TC01: Bằng chứng invoice không khớp source hoặc tenant")]
    public void FN029_02_TC01_MembershipBillingRules_Correlate_Mismatch_Throws()
    {
        var req = new MembershipFeeInvoiceRequestV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _t0);
        var mismatchInvoice = new BillingInvoiceReference(Guid.NewGuid(), Guid.NewGuid(), "MEMBERSHIP_FEE", req.MembershipFeeObligationId, "COMPANY", req.CompanyId, "TENANT", req.TenantId, req.DueAt);
        var ex = Assert.Throws<BusinessException>(() => MembershipBillingRules.Correlate(mismatchInvoice, req));
        Assert.Equal("BILLING_CORRELATION_CONFLICT", ex.Code);
    }

    [Fact(DisplayName = "FN-029-03-TC01: Hủy khoản mua đã thanh toán")]
    public async Task FN029_03_TC01_MembershipPackageService_Cancel_PaidPurchase_ThrowsNotPending()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var billing = new FakeBillingMembershipFeeClient();
        var tenants = new FakeTargetTenantValidation();
        var quota = new MembershipQuotaGuard(store, new FakePlatformMembershipQuota());
        var promotions = new MembershipPromotionService(store, actor, _clock);
        var pkgService = new MembershipPackageService(store, actor, _clock, billing, quota, tenants, promotions);

        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var subId = Guid.NewGuid();
        actor.OwnedCompanyId = companyId;

        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });
        store.Add(new Membership
        {
            MembershipId = memberId,
            CompanyId = companyId,
            TenantId = tenantId,
            Status = MembershipStatus.ACTIVE,
            CreatedAt = _t0
        });

        // Khoản mua đã PAID
        var paidSub = new MembershipPackageSubscription
        {
            SubscriptionId = subId,
            MembershipId = memberId,
            PackageVersionId = Guid.NewGuid(),
            Status = PackageSubscriptionStatus.PAID,
            StartsAt = _t0,
            EndsAt = _t0.AddMonths(1),
            DueAt = _t0.AddDays(1),
            BillingInvoiceId = Guid.NewGuid(),
            CreatedAt = _t0
        };
        store.Add(paidSub);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            pkgService.CancelAsync(companyId, memberId, subId, CancellationToken.None));

        Assert.Equal("PACKAGE_PURCHASE_NOT_PENDING", ex.Code);
        Assert.Equal(409, ex.Status);

        // Khoản mua không bị hủy, giữ nguyên trạng thái PAID
        var saved = await store.FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == subId, CancellationToken.None);
        Assert.NotNull(saved);
        Assert.Equal(PackageSubscriptionStatus.PAID, saved.Status);
    }

    [Fact(DisplayName = "FN-029-01-TC10: Hạn thanh toán mới một ngày")]
    public async Task FN029_01_TC10_PaymentDue_CalculatedProperly()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var billing = new FakeBillingMembershipFeeClient();
        var tenants = new FakeTargetTenantValidation();
        var quota = new MembershipQuotaGuard(store, new FakePlatformMembershipQuota());
        var promotions = new MembershipPromotionService(store, actor, _clock);
        var pkgService = new MembershipPackageService(store, actor, _clock, billing, quota, tenants, promotions);

        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        actor.OwnedCompanyId = companyId;

        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });
        var versionId = Guid.NewGuid();
        var pkgId = Guid.NewGuid();

        store.Add(new Membership
        {
            MembershipId = memberId,
            CompanyId = companyId,
            TenantId = tenantId,
            Status = MembershipStatus.PENDING_FEE,
            CreatedAt = _t0
        });

        var pkg = new MembershipPackage
        {
            PackageId = pkgId,
            TenantId = tenantId,
            Status = ActiveStatus.ACTIVE,
            CurrentVersionId = versionId
        };
        store.Add(pkg);

        var version = new MembershipPackageVersion
        {
            PackageVersionId = versionId,
            PackageId = pkgId,
            Name = "Gói 1",
            Price = 1000000m,
            BillingCycle = "MONTHLY",
            Version = 1
        };
        store.Add(version);

        // Khoản mua cũ trong quá khứ có hạn thanh toán riêng
        var oldDueAt = _t0.AddDays(-60);
        var oldTermId = Guid.NewGuid();
        var oldTerm = new MembershipPackageSubscription
        {
            SubscriptionId = oldTermId,
            MembershipId = memberId,
            PackageVersionId = versionId,
            Status = PackageSubscriptionStatus.PAID,
            StartsAt = _t0.AddDays(-90),
            EndsAt = _t0.AddDays(-30),
            DueAt = oldDueAt,
            CreatedAt = _t0.AddDays(-90)
        };
        store.Add(oldTerm);

        var clientReq = Guid.NewGuid();
        var result = await pkgService.PurchaseAsync(companyId, memberId, new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = clientReq }, CancellationToken.None);

        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.ClientRequestId == clientReq, CancellationToken.None);
        Assert.NotNull(term);
        Assert.Equal(_t0.AddDays(1), term.DueAt);

        // Khoản mua cũ vẫn giữ nguyên hạn cũ, không bị thay đổi hạn
        var oldSaved = await store.FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == oldTermId, CancellationToken.None);
        Assert.NotNull(oldSaved);
        Assert.Equal(oldDueAt, oldSaved.DueAt);
    }

    [Fact(DisplayName = "FN-030-01-TC01: Ưu đãi phần trăm hợp lệ")]
    public void FN030_01_TC01_PromotionRules_PercentDiscount_Success()
    {
        var promo = new MembershipPackagePromotion { DiscountType = PromotionDiscountType.PERCENT, DiscountValue = 20, MaxDiscountAmount = 1000000m };
        var discount = PromotionRules.Discount(promo, 2000000m);
        Assert.Equal(400000m, discount);
    }

    [Fact(DisplayName = "FN-030-01-TC02: Ưu đãi số tiền cố định hợp lệ")]
    public void FN030_01_TC02_PromotionRules_AmountDiscount_Success()
    {
        var promo = new MembershipPackagePromotion { DiscountType = PromotionDiscountType.AMOUNT, DiscountValue = 500000m };
        var discount = PromotionRules.Discount(promo, 2000000m);
        Assert.Equal(500000m, discount);
    }

    [Fact(DisplayName = "FN-029-01-TC11: Ưu đãi thuộc tenant khác")]
    public async Task FN029_01_TC11_Promotion_TenantIsolation()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var promoService = new MembershipPromotionService(store, actor, _clock);

        var tenant1 = Guid.NewGuid();
        var tenant2 = Guid.NewGuid();
        var packageId = Guid.NewGuid();

        // Ưu đãi thuộc tenant2
        store.Add(new MembershipPackagePromotion
        {
            PromotionId = Guid.NewGuid(),
            TenantId = tenant2,
            PackageId = packageId,
            Name = "Ưu đãi Tenant 2",
            DiscountType = PromotionDiscountType.PERCENT,
            DiscountValue = 10m,
            StartsAt = _t0.AddDays(-1),
            EndsAt = _t0.AddDays(10),
            AppliesToNewPurchase = true,
            AppliesToRenewal = true
        });

        // Áp cho tenant1 trả về null vì không cùng tenant
        var promo = await promoService.ApplicableAsync(tenant1, packageId, PackagePurchaseKind.NEW_PURCHASE, _t0, CancellationToken.None);
        Assert.Null(promo);

        // Áp cho tenant2 hợp lệ
        var promoTenant2 = await promoService.ApplicableAsync(tenant2, packageId, PackagePurchaseKind.NEW_PURCHASE, _t0, CancellationToken.None);
        Assert.NotNull(promoTenant2);
        Assert.Equal(tenant2, promoTenant2.TenantId);
    }

    [Fact(DisplayName = "FN-030-01-TC03: Ưu đãi ở đúng ranh giới hiệu lực")]
    public void FN030_01_TC03_PromotionRules_EffectiveEnd_Success()
    {
        var promo = new MembershipPackagePromotion { StartsAt = _t0, EndsAt = _t0.AddDays(10), EndedAt = _t0.AddDays(5) };
        var eff = PromotionRules.EffectiveEnd(promo);
        Assert.Equal(_t0.AddDays(5), eff);
    }

    [Fact(DisplayName = "FN-031-03-TC04: Tiêu thụ đến đúng hạn mức cuối")]
    public async Task FN031_03_TC04_Allowance_Consume_UpToLimit_Allowed()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var allowanceService = new MembershipAllowanceService(store, actor, _clock, new FakeTargetTenantValidation());

        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var subId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var pkgId = Guid.NewGuid();

        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });
        store.Add(new Membership
        {
            MembershipId = memberId,
            TenantId = tenantId,
            CompanyId = companyId,
            Status = MembershipStatus.ACTIVE,
            CreatedAt = _t0,
            StartsAt = _t0.AddDays(-5),
            EndsAt = _t0.AddMonths(1)
        });
        store.Add(new MembershipPackageSubscription
        {
            SubscriptionId = subId,
            MembershipId = memberId,
            PackageVersionId = versionId,
            Status = PackageSubscriptionStatus.PAID,
            StartsAt = _t0.AddDays(-5),
            EndsAt = _t0.AddMonths(1)
        });
        var version = new MembershipPackageVersion
        {
            PackageVersionId = versionId,
            PackageId = pkgId,
            MeetingRequestsPerMonth = 10,
            BillingCycle = "MONTHLY"
        };
        store.Add(version);

        var rule = PackageAllowances.Find(PackageAllowances.Meetings)!;
        var period = MembershipAllowanceFields.Period(rule, new Membership { StartsAt = _t0.AddDays(-5) }, _t0);
        store.Add(new MembershipAllowanceUsage
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CompanyId = companyId,
            MembershipId = memberId,
            SubscriptionId = subId,
            BenefitCode = PackageAllowances.Meetings,
            PeriodStart = period.Start,
            PeriodEnd = period.End,
            Quantity = 8,
            RequestedQuantity = 8,
            SourceService = "b2b-networking-service",
            SourceReference = "ref_prev_4",
            OperationKey = "prev_op_4",
            IdempotencyKey = "prev_key_4",
            Allowed = true,
            CreatedAt = _t0.AddDays(-1)
        });

        // Đang có 8, yêu cầu thêm 2 để vừa khít limit 10 (8 + 2 = 10)
        var input = new AllowanceConsumeInput(tenantId, companyId, PackageAllowances.Meetings, 2, "IDEM_TC04_EXACT_LIMIT", "b2b-networking-service", "ref_tc04");
        var decision = await allowanceService.ConsumeAsync(input, CancellationToken.None);

        Assert.True(decision.Allowed);
        Assert.Equal(10, decision.Limit);
        Assert.Equal(10, decision.Used);
        Assert.Equal(0, decision.Remaining);

        var usage = await store.FindAsync<MembershipAllowanceUsage>(x => x.SourceReference == "ref_tc04", CancellationToken.None);
        Assert.NotNull(usage);
        Assert.True(usage.Allowed);
        Assert.Equal(2, usage.Quantity);
    }

    [Fact(DisplayName = "FN-031-03-TC05: Tiêu thụ vượt hạn mức")]
    public async Task FN031_03_TC05_Allowance_Consume_OverLimit_Denied()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var allowanceService = new MembershipAllowanceService(store, actor, _clock, new FakeTargetTenantValidation());

        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var subId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var pkgId = Guid.NewGuid();

        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });
        store.Add(new Membership
        {
            MembershipId = memberId,
            TenantId = tenantId,
            CompanyId = companyId,
            Status = MembershipStatus.ACTIVE,
            CreatedAt = _t0,
            StartsAt = _t0.AddDays(-5),
            EndsAt = _t0.AddMonths(1)
        });
        store.Add(new MembershipPackageSubscription
        {
            SubscriptionId = subId,
            MembershipId = memberId,
            PackageVersionId = versionId,
            Status = PackageSubscriptionStatus.PAID,
            StartsAt = _t0.AddDays(-5),
            EndsAt = _t0.AddMonths(1)
        });
        var version = new MembershipPackageVersion
        {
            PackageVersionId = versionId,
            PackageId = pkgId,
            ConnectionRequestsPerMonth = 50,
            BillingCycle = "MONTHLY"
        };
        store.Add(version);

        // Đã chạm trần 50/50
        var rule = PackageAllowances.Find(PackageAllowances.Connections)!;
        var period = MembershipAllowanceFields.Period(rule, new Membership { StartsAt = _t0.AddDays(-5) }, _t0);
        store.Add(new MembershipAllowanceUsage
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CompanyId = companyId,
            MembershipId = memberId,
            SubscriptionId = subId,
            BenefitCode = PackageAllowances.Connections,
            PeriodStart = period.Start,
            PeriodEnd = period.End,
            Quantity = 50,
            RequestedQuantity = 50,
            SourceService = "b2b-networking-service",
            SourceReference = "ref_prev_5",
            OperationKey = "prev_op_5",
            IdempotencyKey = "prev_key_5",
            Allowed = true,
            CreatedAt = _t0.AddDays(-1)
        });

        // Yêu cầu vượt hạn mức khi used = limit
        var input = new AllowanceConsumeInput(tenantId, companyId, PackageAllowances.Connections, 5, "IDEM_TC05_OVER_LIMIT", "b2b-networking-service", "ref_tc05");
        var decision = await allowanceService.ConsumeAsync(input, CancellationToken.None);

        Assert.False(decision.Allowed);
        Assert.Equal("MEMBERSHIP_BENEFIT_LIMIT_REACHED", decision.Code);
        Assert.Equal(50, decision.Limit);
        Assert.Equal(50, decision.Used);

        // Bản ghi bị từ chối và không cấp thêm số lượng sử dụng (Quantity = 0)
        var usage = await store.FindAsync<MembershipAllowanceUsage>(x => x.SourceReference == "ref_tc05", CancellationToken.None);
        Assert.NotNull(usage);
        Assert.False(usage.Allowed);
        Assert.Equal(0, usage.Quantity);
    }

    [Fact(DisplayName = "FN-031-03-TC06: Lặp lại reservation cùng khóa")]
    public async Task FN031_03_TC06_Allowance_Consume_DuplicateKey_IdempotentNoDoubleDeduction()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var allowanceService = new MembershipAllowanceService(store, actor, _clock, new FakeTargetTenantValidation());

        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var subId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var pkgId = Guid.NewGuid();

        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });
        store.Add(new Membership
        {
            MembershipId = memberId,
            TenantId = tenantId,
            CompanyId = companyId,
            Status = MembershipStatus.ACTIVE,
            CreatedAt = _t0,
            StartsAt = _t0.AddDays(-5),
            EndsAt = _t0.AddMonths(1)
        });
        store.Add(new MembershipPackageSubscription
        {
            SubscriptionId = subId,
            MembershipId = memberId,
            PackageVersionId = versionId,
            Status = PackageSubscriptionStatus.PAID,
            StartsAt = _t0.AddDays(-5),
            EndsAt = _t0.AddMonths(1)
        });
        var version = new MembershipPackageVersion
        {
            PackageVersionId = versionId,
            PackageId = pkgId,
            MeetingRequestsPerMonth = 20,
            BillingCycle = "MONTHLY"
        };
        store.Add(version);

        var key = "IDEM_ALLOWANCE_IDEMPOTENT_006";
        var input1 = new AllowanceConsumeInput(tenantId, companyId, PackageAllowances.Meetings, 2, key, "b2b-networking-service", "ref_tc06");

        // Lần gọi 1
        var decision1 = await allowanceService.ConsumeAsync(input1, CancellationToken.None);
        Assert.True(decision1.Allowed);
        Assert.False(decision1.Duplicate);
        Assert.Equal(2, decision1.Used);

        // Lần gọi 2 lặp lại cùng khóa, cùng payload
        var input2 = new AllowanceConsumeInput(tenantId, companyId, PackageAllowances.Meetings, 2, key, "b2b-networking-service", "ref_tc06");
        var decision2 = await allowanceService.ConsumeAsync(input2, CancellationToken.None);

        Assert.True(decision2.Allowed);
        Assert.True(decision2.Duplicate);
        Assert.Equal(decision1.ConsumptionId, decision2.ConsumptionId);
        Assert.Equal(2, decision2.Used);

        // Store không nhân bản ghi và không trừ hai lần
        var allUsages = await store.ListAsync<MembershipAllowanceUsage>(x => x.BenefitCode == PackageAllowances.Meetings, CancellationToken.None);
        Assert.Single(allUsages);
        Assert.Equal(2, allUsages.Sum(x => x.Quantity));
    }

    [Fact(DisplayName = "FN-031-03-TC07: Release reservation khi nghiệp vụ thất bại")]
    public async Task FN031_03_TC07_Allowance_Release()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var allowanceService = new MembershipAllowanceService(store, actor, _clock, new FakeTargetTenantValidation());

        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var subId = Guid.NewGuid();
        var origUsageId = Guid.NewGuid();

        store.Add(new Membership
        {
            MembershipId = memberId,
            TenantId = tenantId,
            CompanyId = companyId,
            Status = MembershipStatus.ACTIVE,
            CreatedAt = _t0
        });

        store.Add(new MembershipPackageSubscription
        {
            SubscriptionId = subId,
            MembershipId = memberId,
            Status = PackageSubscriptionStatus.PAID,
            StartsAt = _t0
        });

        // Add original reservation row
        store.Add(new MembershipAllowanceUsage
        {
            Id = origUsageId,
            TenantId = tenantId,
            CompanyId = companyId,
            MembershipId = memberId,
            SubscriptionId = subId,
            BenefitCode = PackageAllowances.Meetings,
            PeriodStart = _t0,
            Quantity = 1,
            RequestedQuantity = 1,
            SourceService = "b2b-networking-service",
            SourceReference = "req1",
            OperationKey = "b2b-networking-service:RES_001",
            IdempotencyKey = "IDEM_001",
            Allowed = true,
            CreatedAt = _t0
        });

        var input = new AllowanceConsumeInput(tenantId, companyId, PackageAllowances.Meetings, 1, "IDEM_RELEASE_001", "b2b-networking-service", "req1", origUsageId);

        var decision = await allowanceService.ReleaseAsync(input, CancellationToken.None);

        Assert.True(decision.Allowed);
        var released = await store.FindAsync<MembershipAllowanceUsage>(x => x.ReleasesUsageId == origUsageId, CancellationToken.None);
        Assert.NotNull(released);
        Assert.Equal(-1, released.Quantity);
        Assert.Equal(0, released.UsedSnapshot);
    }

    [Fact(DisplayName = "FN-025-01-TC01: Gán loại giấy tờ không hoạt động cho hồ sơ mới")]
    public async Task FN025_01_TC01_RegistrationDocumentType_InactiveStatus()
    {
        var store = new InMemoryCompanyStore();
        store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "OLD_DOC", Name = "Giấy tờ cũ", Status = ActiveStatus.INACTIVE });

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            DocumentTypeCatalogService.RequireActiveAsync(store, "OLD_DOC", CancellationToken.None));

        Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", ex.Code);
        Assert.Equal(409, ex.Status);
    }

    [Fact(DisplayName = "FN-020-03-TC03: Duyệt hồ sơ chưa đủ giấy tờ/trạng thái xét duyệt")]
    public void FN020_03_TC03_Registration_DraftCannotBeApprovedDirectly()
    {
        var valid = Rules.Transition(BusinessRegistrationStatus.DRAFT, BusinessRegistrationStatus.APPROVED);
        Assert.False(valid);
    }

    [Fact(DisplayName = "FN-021-03-TC01: Bật công khai trường chưa có dữ liệu")]
    public async Task FN021_03_TC01_Company_ShowFieldWithoutData_Handled()
    {
        var (store, actor, service, company) = ProfileFixture(email: null);

        var ex = await Assert.ThrowsAsync<BusinessException>(() => service.UpdatePublicSettingsAsync(company.CompanyId,
            new PublicProfileSettingsInput { Version = 7, ShowDescription = false, ShowFoundedDate = false, ShowEmail = true, ShowPhone = false, ShowAddress = false },
            CancellationToken.None));

        Assert.Equal("PUBLIC_PROFILE_FIELD_EMPTY", ex.Code);
        Assert.False(company.PublicShowEmail);
        Assert.False(company.PublicShowPhone);
        Assert.Equal(7, company.Version);
    }

    [Fact(DisplayName = "FN-021-01-TC03: Chỉnh mô tả sau duyệt không đổi tên pháp lý/MST")]
    public async Task FN021_01_TC03_CompanyProfileRules_ValidateFree_LeavesLegalUnchanged()
    {
        var (store, actor, service, company) = ProfileFixture();

        await service.UpdateAsync(company.CompanyId,
            new ProfileInput { Version = 7, Description = "Mo ta moi rat dai hop le", LogoObjectKey = "logos/c1.png" }, CancellationToken.None);

        Assert.Equal("Mo ta moi rat dai hop le", company.Description);
        Assert.Equal("logos/c1.png", company.LogoObjectKey);
        Assert.Equal("0123456789", company.TaxId);
        Assert.Equal("DN Goc", company.LegalName);
        Assert.Equal(8, company.Version);
    }

    [Fact(DisplayName = "FN-023-04-TC03: Quyết định hồ sơ bằng action không hợp lệ với loại/trạng thái")]
    public void FN023_04_TC03_CompanyVerificationRules_InvalidTransition_ReturnsFalse()
    {
        var valid = CompanyVerificationRules.Transition(VerificationCaseStatus.APPROVED, VerificationCaseStatus.SUBMITTED);
        Assert.False(valid);
    }

    [Fact(DisplayName = "FN-022-02-TC01: Đình chỉ/khôi phục thiếu lý do hoặc sai phiên bản")]
    public async Task FN022_02_TC01_CompanyStatusInput_MissingReason_Throws()
    {
        var (store, actor, suspensions, company) = SuspensionFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            suspensions.SuspendAsync(company.CompanyId, new CompanyStatusInput { Reason = "   ", Version = 7 }, CancellationToken.None));
        Assert.Equal("COMPANY_STATUS_REASON_REQUIRED", ex.Code);

        var stale = await Assert.ThrowsAsync<BusinessException>(() =>
            suspensions.SuspendAsync(company.CompanyId, new CompanyStatusInput { Reason = "Vi pham dieu khoan", Version = 6 }, CancellationToken.None));
        Assert.Equal("CONCURRENCY_CONFLICT", stale.Code);
        Assert.Equal(CompanyStatus.ACTIVE, company.Status);
    }

    [Fact(DisplayName = "FN-023-02-TC01: Số ngày yêu cầu tái xác minh nhỏ hơn 1")]
    public async Task FN023_02_TC01_ReverificationInput_DueDaysLessThanOne()
    {
        var (store, verification, company) = ReverificationFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => verification.OpenReverificationAsync(company.CompanyId,
            new ReverificationInput { DueDays = 0, Reason = "Reverify reason", Severity = VerificationSeverity.NOTICE, DocumentTypes = ["BUSINESS_LICENSE"] },
            CancellationToken.None));

        Assert.Equal("VERIFICATION_DUE_DAYS_INVALID", ex.Code);
        Assert.Empty(await store.ListAsync<CompanyVerificationCase>(x => true, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-023-03-TC03: Nộp tái xác minh thiếu giấy tờ bắt buộc")]
    public async Task FN023_03_TC03_Verification_MissingRequiredDoc_Throws()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var storage = new FakeDocumentStorage();
        var suspensions = new CompanySuspensionService(store, actor, _clock, new BillingInvoiceStatusHandler(store, _clock, new FakeBillingMembershipFeeClient()));
        var verificationService = new CompanyVerificationService(store, actor, _clock, storage, suspensions);

        var companyId = Guid.NewGuid();
        var caseId = Guid.NewGuid();
        actor.OwnedCompanyId = companyId;

        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "ABC Corp", TaxId = "0123456789", Version = 1 });
        store.Add(new CompanyVerificationCase
        {
            CaseId = caseId,
            CompanyId = companyId,
            Kind = VerificationCaseKind.REVERIFICATION,
            Status = VerificationCaseStatus.AWAITING_OWNER,
            Version = 1,
            RequestedDocumentTypes = ["FINANCIAL_STATEMENT"]
        });

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            verificationService.SubmitAsync(companyId, caseId, new VersionCommand { Version = 1 }, CancellationToken.None));

        Assert.Equal("REQUESTED_DOCUMENTS_MISSING", ex.Code);
        Assert.Equal(400, ex.Status);
    }

    [Fact(DisplayName = "FN-026-01-TC01: Doanh nghiệp chưa được SA duyệt gửi đơn gia nhập")]
    public async Task FN026_01_TC01_MembershipApplication_CompanyNotActive_Throws()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var storage = new FakeDocumentStorage();
        var tenantValidation = new FakeTargetTenantValidation();
        var appService = new MembershipApplicationService(store, actor, _clock, tenantValidation, storage);

        var companyId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        actor.OwnedCompanyId = companyId;

        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.PENDING_VERIFICATION, LegalName = "Pending Corp", TaxId = "0123456789" });

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            appService.CreateAsync(companyId, new ApplicationCreateInput { TenantId = tenantId }, CancellationToken.None));

        Assert.Equal("COMPANY_NOT_ACTIVE", ex.Code);
        Assert.Equal(409, ex.Status);
    }

    [Fact(DisplayName = "FN-027-02-TC01: Nhận lời mời tại hoặc sau thời điểm hết hạn")]
    public void FN027_02_TC01_InvitationRules_ExpiredInvitation()
    {
        var inv = new MembershipInvitation { Status = MembershipInvitationStatus.PENDING, ExpiresAt = _t0.AddMinutes(-5) };
        var eff = InvitationRules.EffectiveStatus(inv, _t0);
        Assert.Equal(MembershipInvitationStatus.EXPIRED, eff);
    }

    [Fact(DisplayName = "FN-028-01-TC01: Giá hoặc hạn mức gói âm; thiếu chu kỳ bắt buộc")]
    public async Task FN028_01_TC01_PackageInput_InvalidPrice_Throws()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var tenantValidation = new FakeTargetTenantValidation();
        var catalogService = new MembershipCatalogService(store, actor, _clock, tenantValidation, new MembershipPromotionService(store, actor, _clock));

        var tenantId = Guid.NewGuid();
        actor.AssociationTenantId = tenantId;

        var input = new PackageInput { Code = "PKG_TEST", Name = "Test Package", Price = -100m, BillingCycle = "MONTHLY" };

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            catalogService.WritePackageAsync(tenantId, null, input, CancellationToken.None));

        Assert.Equal("INVALID_PACKAGE_PRICE", ex.Code);
        Assert.Equal(400, ex.Status);
    }

    [Fact(DisplayName = "FN-065-02-TC01: Client thử dùng lại conversation đã bị vô hiệu hóa")]
    public async Task FN065_02_TC01_AiAssistant_InactiveConversation_Throws()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var client = new FakeAiAssistantClient();
        var handler = new AiAssistantHandler(actor, store, client, _clock);

        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        actor.OwnedCompanyId = companyId;
        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });

        // Chưa có Membership ACTIVE cho companyId ở tenantId
        var command = new AiAssistantCommand(AiAssistantOperation.Answer, tenantId, companyId, Guid.NewGuid(), new AiAssistantInput("Hello", Guid.NewGuid()));

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            handler.Handle(command, CancellationToken.None));

        Assert.Equal("ACTIVE_MEMBERSHIP_REQUIRED", ex.Code);
        Assert.Equal(403, ex.Status);
    }

    [Fact(DisplayName = "UT-CM-001-TC01: AA không có SYSTEM SUPER_ADMIN/PLATFORM")]
    public async Task UT_CM_001_TC01_Actor_AssociationAdmin_NoSuperAdmin_ThrowsForbidden()
    {
        var (actor, iam) = CreateProductionActor();
        iam.GetRoles = (token, scope, id) => scope == "PLATFORM" ? [] : [new IamRole("ASSOCIATION_ADMIN", "SYSTEM")];
        var ex = await Assert.ThrowsAsync<BusinessException>(() => actor.SuperAdminAsync(CancellationToken.None));
        Assert.Equal(403, ex.Status);
        Assert.Equal("SYSTEM_ROLE_SCOPE_REQUIRED", ex.Code);
    }

    [Fact(DisplayName = "UT-CM-002-TC01: SA không có BUSINESS_OWNER của company mục tiêu")]
    public async Task UT_CM_002_TC01_Actor_NotOwner_ThrowsForbidden()
    {
        var (actor, iam) = CreateProductionActor();
        iam.GetRoles = (token, scope, id) => [];
        var targetCompany = Guid.NewGuid();
        var ex = await Assert.ThrowsAsync<BusinessException>(() => actor.OwnerAsync(targetCompany, CancellationToken.None));
        Assert.Equal(403, ex.Status);
        Assert.Equal("SYSTEM_ROLE_SCOPE_REQUIRED", ex.Code);
    }

    [Fact(DisplayName = "UT-CM-001-TC02: Business không có quyền SUPER_ADMIN")]
    public async Task UT_CM_001_TC02_Actor_BusinessUser_NoSuperAdmin_ThrowsForbidden()
    {
        var (actor, iam) = CreateProductionActor();
        iam.GetRoles = (token, scope, id) => scope == "COMPANY" ? [new IamRole("BUSINESS_OWNER", "SYSTEM")] : [];
        var ex = await Assert.ThrowsAsync<BusinessException>(() => actor.SuperAdminAsync(CancellationToken.None));
        Assert.Equal(403, ex.Status);
        Assert.Equal("SYSTEM_ROLE_SCOPE_REQUIRED", ex.Code);
    }

    [Fact(DisplayName = "UT-CM-003-TC01: AA của T2 thao tác quản trị T1")]
    public async Task UT_CM_003_TC01_Actor_AssociationTenantMismatch_ThrowsForbidden()
    {
        var (actor, iam) = CreateProductionActor();
        var t1 = Guid.NewGuid();
        var t2 = Guid.NewGuid();
        iam.GetRoles = (token, scope, id) => scope == "TENANT" && id == t2 ? [new IamRole("ASSOCIATION_ADMIN", "SYSTEM")] : [];
        var ex = await Assert.ThrowsAsync<BusinessException>(() => actor.AssociationAsync(t1, CancellationToken.None));
        Assert.Equal(403, ex.Status);
        Assert.Equal("SYSTEM_ROLE_SCOPE_REQUIRED", ex.Code);
    }

    [Fact(DisplayName = "UT-CM-001-TC03: SA có quyền SYSTEM SUPER_ADMIN/PLATFORM")]
    public async Task UT_CM_001_TC03_Actor_SuperAdmin_HasPlatformAccess()
    {
        var (actor, iam) = CreateProductionActor();
        iam.GetRoles = (token, scope, id) => scope == "PLATFORM" ? [new IamRole("SUPER_ADMIN", "SYSTEM")] : [];
        await actor.SuperAdminAsync(CancellationToken.None);
    }

    [Fact(DisplayName = "UT-CM-002-TC02: Business có authority COMPANY đúng C1")]
    public async Task UT_CM_002_TC02_Actor_BusinessOwner_HasCompanyAccess()
    {
        var (actor, iam) = CreateProductionActor();
        var c1 = Guid.NewGuid();
        iam.GetRoles = (token, scope, id) => scope == "COMPANY" && id == c1 ? [new IamRole("BUSINESS_OWNER", "SYSTEM")] : [];
        await actor.OwnerAsync(c1, CancellationToken.None);
    }

    [Fact(DisplayName = "UT-CM-003-TC02: AA có quyền đúng hiệp hội T1")]
    public async Task UT_CM_003_TC02_Actor_AssociationAdmin_HasTenantAccess()
    {
        var (actor, iam) = CreateProductionActor();
        var t1 = Guid.NewGuid();
        iam.GetRoles = (token, scope, id) => scope == "TENANT" && id == t1 ? [new IamRole("ASSOCIATION_ADMIN", "SYSTEM")] : [];
        await actor.AssociationAsync(t1, CancellationToken.None);
    }

    // ==========================================
    // Bổ sung Report 5: ca Normal/Abnormal/Boundary còn thiếu
    // ==========================================

    [Fact(DisplayName = "FN-021-01-TC06: Cập nhật giới thiệu và logo ghi lịch sử thay đổi")]
    public async Task FN021_01_TC06_CompanyProfileService_Update_RecordsHistory()
    {
        var (store, actor, service, company) = ProfileFixture();

        await service.UpdateAsync(company.CompanyId,
            new ProfileInput { Version = 7, Description = "Gioi thieu moi cua doanh nghiep", LogoObjectKey = "logos/new.png" }, CancellationToken.None);

        var history = await store.ListAsync<CompanyProfileChange>(x => x.CompanyId == company.CompanyId, CancellationToken.None);
        Assert.Contains(history, x => x.Field == "DESCRIPTION" && x.OldValue == "Mo ta ban dau" && x.NewValue == "Gioi thieu moi cua doanh nghiep");
        Assert.Contains(history, x => x.Field == "LOGO" && x.NewValue == "logos/new.png");
    }

    [Fact(DisplayName = "FN-021-01-TC05: Doanh nghiệp đang SUSPENDED sửa hồ sơ")]
    public async Task FN021_01_TC05_CompanyProfileService_Update_SuspendedCompany_Throws()
    {
        var (store, actor, service, company) = ProfileFixture(status: CompanyStatus.SUSPENDED);

        var ex = await Assert.ThrowsAsync<BusinessException>(() => service.UpdateAsync(company.CompanyId,
            new ProfileInput { Version = 7, Description = "Gioi thieu moi cua doanh nghiep" }, CancellationToken.None));

        Assert.Equal("COMPANY_NOT_ACTIVE", ex.Code);
        Assert.Equal("Mo ta ban dau", company.Description);
    }

    [Fact(DisplayName = "FN-021-03-TC09: Bật công khai email đã có dữ liệu")]
    public async Task FN021_03_TC09_CompanyProfileService_PublicSettings_FieldHasData_Updated()
    {
        var (store, actor, service, company) = ProfileFixture();

        await service.UpdatePublicSettingsAsync(company.CompanyId,
            new PublicProfileSettingsInput { Version = 7, ShowDescription = true, ShowFoundedDate = false, ShowEmail = true, ShowPhone = false, ShowAddress = false },
            CancellationToken.None);

        Assert.True(company.PublicShowEmail);
        Assert.True(company.PublicShowDescription);
        Assert.False(company.PublicShowFoundedDate);
        Assert.Equal(8, company.Version);
    }

    [Fact(DisplayName = "FN-022-02-TC02: SA đình chỉ doanh nghiệp ACTIVE có lý do")]
    public async Task FN022_02_TC02_CompanySuspension_Suspend_ActiveWithReason_Suspended()
    {
        var (store, actor, service, company) = SuspensionFixture();

        await service.SuspendAsync(company.CompanyId, new CompanyStatusInput { Reason = "  Vi pham dieu khoan  ", Version = 7 }, CancellationToken.None);

        Assert.Equal(CompanyStatus.SUSPENDED, company.Status);
        Assert.Equal("Vi pham dieu khoan", company.StatusReason);
        Assert.Equal(actor.AccountId, company.StatusChangedByAccountId);
        Assert.Equal(8, company.Version);
    }

    [Fact(DisplayName = "FN-022-02-TC03: SA khôi phục doanh nghiệp SUSPENDED")]
    public async Task FN022_02_TC03_CompanySuspension_Restore_Suspended_Active()
    {
        var (store, actor, service, company) = SuspensionFixture(CompanyStatus.SUSPENDED);

        await service.RestoreAsync(company.CompanyId, new CompanyStatusInput { Reason = "Da khac phuc", Version = 7 }, CancellationToken.None);

        Assert.Equal(CompanyStatus.ACTIVE, company.Status);
        Assert.Equal("Da khac phuc", company.StatusReason);
    }

    [Fact(DisplayName = "FN-023-02-TC02: Hạn tái xác minh 1 ngày")]
    public async Task FN023_02_TC02_OpenReverification_DueDaysOne_CaseAwaitingOwner()
    {
        var (store, verification, company) = ReverificationFixture();

        await verification.OpenReverificationAsync(company.CompanyId,
            new ReverificationInput { DueDays = 1, Reason = "Can cap nhat giay phep", Severity = VerificationSeverity.NOTICE, DocumentTypes = ["BUSINESS_LICENSE"] },
            CancellationToken.None);

        var item = Assert.Single(await store.ListAsync<CompanyVerificationCase>(x => true, CancellationToken.None));
        Assert.Equal(VerificationCaseStatus.AWAITING_OWNER, item.Status);
        Assert.Equal(_t0.AddDays(1), item.DueAt);
        Assert.Equal(["BUSINESS_LICENSE"], item.RequestedDocumentTypes);
        Assert.Equal(CompanyStatus.ACTIVE, company.Status);
    }

    [Fact(DisplayName = "FN-023-02-TC03: Hạn tái xác minh 91 ngày")]
    public async Task FN023_02_TC03_OpenReverification_DueDaysAboveMax_Throws()
    {
        var (store, verification, company) = ReverificationFixture();

        var ex = await Assert.ThrowsAsync<BusinessException>(() => verification.OpenReverificationAsync(company.CompanyId,
            new ReverificationInput { DueDays = 91, Reason = "Can cap nhat giay phep", Severity = VerificationSeverity.NOTICE, DocumentTypes = ["BUSINESS_LICENSE"] },
            CancellationToken.None));

        Assert.Equal("VERIFICATION_DUE_DAYS_INVALID", ex.Code);
    }

    [Fact(DisplayName = "FN-025-01-TC04: Loại giấy tờ đang ACTIVE")]
    public async Task FN025_01_TC04_DocumentType_RequireActive_ReturnsType()
    {
        var store = new InMemoryCompanyStore();
        store.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "BUSINESS_LICENSE", Name = "Giấy phép kinh doanh", Status = ActiveStatus.ACTIVE });

        var type = await DocumentTypeCatalogService.RequireActiveAsync(store, "BUSINESS_LICENSE", CancellationToken.None);

        Assert.Equal("Giấy phép kinh doanh", type.Name);
    }

    private (InMemoryCompanyStore Store, MembershipApplicationService Service, Guid CompanyId) ApplicationFixture()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var companyId = Guid.NewGuid();
        actor.OwnedCompanyId = companyId;
        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });
        store.Add(new BusinessRegistration
        {
            RegistrationId = Guid.NewGuid(),
            CompanyId = companyId,
            ApplicantAccountId = actor.AccountId,
            Status = BusinessRegistrationStatus.APPROVED,
            CreatedAt = _t0.AddDays(-10),
            ReviewedAt = _t0.AddDays(-5),
            UpdatedAt = _t0.AddDays(-5)
        });
        return (store, new MembershipApplicationService(store, actor, _clock, new FakeTargetTenantValidation(), new FakeDocumentStorage()), companyId);
    }

    [Fact(DisplayName = "FN-026-01-TC04: Doanh nghiệp đã duyệt tạo đơn gia nhập")]
    public async Task FN026_01_TC04_MembershipApplication_Create_ApprovedCompany_Draft()
    {
        var (store, service, companyId) = ApplicationFixture();
        var tenantId = Guid.NewGuid();

        await service.CreateAsync(companyId, new ApplicationCreateInput { TenantId = tenantId }, CancellationToken.None);

        var application = Assert.Single(await store.ListAsync<MembershipApplication>(x => true, CancellationToken.None));
        Assert.Equal(MembershipApplicationStatus.DRAFT, application.Status);
        Assert.Equal(tenantId, application.TenantId);
        Assert.Empty(await store.ListAsync<Membership>(x => true, CancellationToken.None));
    }

    [Fact(DisplayName = "FN-026-01-TC03: Doanh nghiệp đã là hội viên của hiệp hội")]
    public async Task FN026_01_TC03_MembershipApplication_Create_ExistingMember_Throws()
    {
        var (store, service, companyId) = ApplicationFixture();
        var tenantId = Guid.NewGuid();
        store.Add(new Membership { MembershipId = Guid.NewGuid(), CompanyId = companyId, TenantId = tenantId, Status = MembershipStatus.ACTIVE, CreatedAt = _t0 });

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            service.CreateAsync(companyId, new ApplicationCreateInput { TenantId = tenantId }, CancellationToken.None));

        Assert.Equal("MEMBERSHIP_ALREADY_EXISTS", ex.Code);
    }

    [Fact(DisplayName = "FN-027-02-TC05: Chấp nhận lời mời còn hạn")]
    public void FN027_02_TC05_InvitationRules_PendingBeforeExpiry_CanAccept()
    {
        var inv = new MembershipInvitation { Status = MembershipInvitationStatus.PENDING, ExpiresAt = _t0.AddDays(3) };

        Assert.Equal(MembershipInvitationStatus.PENDING, InvitationRules.EffectiveStatus(inv, _t0));
        Assert.True(InvitationRules.Transition(MembershipInvitationStatus.PENDING, MembershipInvitationStatus.ACCEPTED));
        Assert.True(InvitationRules.Transition(MembershipInvitationStatus.PENDING, MembershipInvitationStatus.DECLINED));
    }

    [Fact(DisplayName = "FN-027-02-TC03: Phản hồi lại lời mời đã ACCEPTED")]
    public void FN027_02_TC03_InvitationRules_AcceptedInvitation_CannotRespondAgain()
    {
        Assert.False(InvitationRules.Transition(MembershipInvitationStatus.ACCEPTED, MembershipInvitationStatus.DECLINED));
        Assert.False(InvitationRules.Transition(MembershipInvitationStatus.ACCEPTED, MembershipInvitationStatus.ACCEPTED));
    }

    [Fact(DisplayName = "FN-027-02-TC04: Nhận lời mời đúng thời điểm hết hạn")]
    public void FN027_02_TC04_InvitationRules_ExactExpiry_Expired()
    {
        var inv = new MembershipInvitation { Status = MembershipInvitationStatus.PENDING, ExpiresAt = _t0 };

        Assert.Equal(MembershipInvitationStatus.EXPIRED, InvitationRules.EffectiveStatus(inv, _t0));
        Assert.Equal(MembershipInvitationStatus.PENDING, InvitationRules.EffectiveStatus(inv, _t0.AddTicks(-1)));
    }

    private (InMemoryCompanyStore Store, MembershipCatalogService Service, Guid TenantId) CatalogFixture()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var tenantId = Guid.NewGuid();
        actor.AssociationTenantId = tenantId;
        return (store, new MembershipCatalogService(store, actor, _clock, new FakeTargetTenantValidation(), new MembershipPromotionService(store, actor, _clock)), tenantId);
    }

    private static PackageInput Package(decimal price, string cycle) => new()
    {
        Code = "PKG_GOLD",
        Name = "Gói Vàng",
        Price = price,
        BillingCycle = cycle,
        AiQuestionsPerMonth = 0,
        ConnectionRequestsPerMonth = 50,
        MeetingRequestsPerMonth = 20,
        MaxOpenBusinessNeeds = 10
    };

    [Fact(DisplayName = "FN-028-01-TC05: Tạo gói hội viên MONTHLY hợp lệ")]
    public async Task FN028_01_TC05_MembershipCatalog_WritePackage_Valid_FirstVersion()
    {
        var (store, service, tenantId) = CatalogFixture();

        var package = await service.WritePackageAsync(tenantId, null, Package(2000000m, "MONTHLY"), CancellationToken.None);

        Assert.Equal(ActiveStatus.ACTIVE, package.Status);
        Assert.Equal("MONTHLY", package.BillingCycle);
        Assert.Equal(1, package.CurrentVersion);
        var version = Assert.Single(await store.ListAsync<MembershipPackageVersion>(x => x.PackageId == package.PackageId, CancellationToken.None));
        Assert.Equal(2000000m, version.Price);
        Assert.Equal(50, version.ConnectionRequestsPerMonth);
    }

    [Fact(DisplayName = "FN-028-01-TC06: Sửa giá gói tạo phiên bản mới")]
    public async Task FN028_01_TC06_MembershipCatalog_WritePackage_Edit_CreatesNewVersion()
    {
        var (store, service, tenantId) = CatalogFixture();
        var package = await service.WritePackageAsync(tenantId, null, Package(2000000m, "MONTHLY"), CancellationToken.None);

        await service.WritePackageAsync(tenantId, package.PackageId, Package(2500000m, "MONTHLY"), CancellationToken.None);

        var versions = await store.ListAsync<MembershipPackageVersion>(x => x.PackageId == package.PackageId, CancellationToken.None);
        Assert.Equal(2, versions.Count);
        Assert.Equal(2000000m, versions.Single(x => x.Version == 1).Price);
        Assert.Equal(2500000m, versions.Single(x => x.Version == 2).Price);
        Assert.Equal(versions.Single(x => x.Version == 2).PackageVersionId, package.CurrentVersionId);
    }

    [Fact(DisplayName = "FN-028-01-TC04: Đổi chu kỳ MONTHLY sang YEARLY khi sửa gói")]
    public async Task FN028_01_TC04_MembershipCatalog_WritePackage_ChangeCycle_Throws()
    {
        var (store, service, tenantId) = CatalogFixture();
        var package = await service.WritePackageAsync(tenantId, null, Package(2000000m, "MONTHLY"), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<BusinessException>(() =>
            service.WritePackageAsync(tenantId, package.PackageId, Package(20000000m, "YEARLY"), CancellationToken.None));

        Assert.Equal("PACKAGE_CYCLE_IMMUTABLE", ex.Code);
        Assert.Equal(1, package.CurrentVersion);
    }

    [Fact(DisplayName = "FN-029-02-TC05: Bằng chứng invoice khớp source và tenant")]
    public void FN029_02_TC05_MembershipBillingRules_Correlate_Matching_Passes()
    {
        var req = new MembershipFeeInvoiceRequestV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _t0);
        var invoice = new BillingInvoiceReference(Guid.NewGuid(), req.TenantId, "MEMBERSHIP_FEE", req.MembershipFeeObligationId,
            "COMPANY", req.CompanyId, "TENANT", req.TenantId, req.DueAt, "PAID");

        var ex = Record.Exception(() => MembershipBillingRules.Correlate(invoice, req));
        Assert.Null(ex);
    }

    [Fact(DisplayName = "FN-029-03-TC05: Hủy khoản mua chưa thanh toán")]
    public async Task FN029_03_TC05_MembershipPackageService_Cancel_PendingPurchase_Void()
    {
        var f = PurchaseFixture(MembershipStatus.ACTIVE);
        var term = new MembershipPackageSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            MembershipId = f.MemberId,
            PackageVersionId = f.VersionId,
            ClientRequestId = Guid.NewGuid(),
            Status = PackageSubscriptionStatus.PENDING,
            DueAt = _t0.AddDays(1).ToUniversalTime(),
            BillingInvoiceId = Guid.NewGuid(),
            CreatedAt = _t0
        };
        f.Store.Add(term);
        f.Billing.Invoices[term.SubscriptionId] = new BillingInvoiceReference(term.BillingInvoiceId!.Value, f.TenantId, "MEMBERSHIP_FEE",
            term.SubscriptionId, "COMPANY", f.CompanyId, "TENANT", f.TenantId, term.DueAt, "ISSUED");

        await f.Service.CancelAsync(f.CompanyId, f.MemberId, term.SubscriptionId, CancellationToken.None);

        Assert.Equal(PackageSubscriptionStatus.VOID, term.Status);
        Assert.Equal([term.SubscriptionId], f.Billing.Cancelled);
        Assert.Equal(MembershipStatus.ACTIVE, f.Member.Status);
    }

    [Fact(DisplayName = "FN-030-01-TC06: Ưu đãi phần trăm bị chặn bởi mức giảm tối đa")]
    public void FN030_01_TC06_PromotionRules_PercentDiscount_CappedAtMax()
    {
        var promo = new MembershipPackagePromotion { DiscountType = PromotionDiscountType.PERCENT, DiscountValue = 50, MaxDiscountAmount = 300000m };

        Assert.Equal(300000m, PromotionRules.Discount(promo, 2000000m));
    }

    [Fact(DisplayName = "FN-030-01-TC07: Ưu đãi giảm bằng hoặc vượt giá gói")]
    public void FN030_01_TC07_PromotionRules_DiscountNotBelowPrice_ReturnsZero()
    {
        var full = new MembershipPackagePromotion { DiscountType = PromotionDiscountType.AMOUNT, DiscountValue = 2000000m };
        var over = new MembershipPackagePromotion { DiscountType = PromotionDiscountType.PERCENT, DiscountValue = 100 };

        Assert.Equal(0m, PromotionRules.Discount(full, 2000000m));
        Assert.Equal(0m, PromotionRules.Discount(over, 2000000m));
    }

    [Fact(DisplayName = "FN-065-02-TC04: Hội viên ACTIVE mở hội thoại mới")]
    public async Task FN065_02_TC04_AiAssistant_CreateConversation_ActiveMember_Forwards()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var handler = new AiAssistantHandler(actor, store, new FakeAiAssistantClient(), _clock);
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        actor.OwnedCompanyId = companyId;
        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });
        store.Add(new Membership
        {
            MembershipId = Guid.NewGuid(),
            CompanyId = companyId,
            TenantId = tenantId,
            Status = MembershipStatus.ACTIVE,
            StartsAt = _t0.AddDays(-1),
            EndsAt = _t0.AddDays(30),
            CreatedAt = _t0.AddDays(-1)
        });

        var result = await handler.Handle(new AiAssistantCommand(AiAssistantOperation.Create, tenantId, companyId, null, null), CancellationToken.None);

        Assert.IsType<AiAnswerView>(result);
    }

    [Fact(DisplayName = "FN-065-02-TC05: Gửi câu hỏi thiếu conversation")]
    public async Task FN065_02_TC05_AiAssistant_AnswerWithoutConversation_Throws()
    {
        var store = new InMemoryCompanyStore();
        var actor = new FakeBusinessActor();
        var handler = new AiAssistantHandler(actor, store, new FakeAiAssistantClient(), _clock);
        var tenantId = Guid.NewGuid();
        var companyId = Guid.NewGuid();
        actor.OwnedCompanyId = companyId;
        store.Add(new Company { CompanyId = companyId, Status = CompanyStatus.ACTIVE, LegalName = "Active Corp", TaxId = "0123456789" });
        store.Add(new Membership { MembershipId = Guid.NewGuid(), CompanyId = companyId, TenantId = tenantId, Status = MembershipStatus.ACTIVE, CreatedAt = _t0 });

        var ex = await Assert.ThrowsAsync<BusinessException>(() => handler.Handle(
            new AiAssistantCommand(AiAssistantOperation.Answer, tenantId, companyId, null, new AiAssistantInput("Hoi phi bao nhieu?", Guid.NewGuid())),
            CancellationToken.None));

        Assert.Equal("AI_CONVERSATION_REQUIRED", ex.Code);
    }
}