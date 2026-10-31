using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

// Bổ sung Report 5: các Function chưa có ca unit (FN-012-01, FN-014-02, FN-014-03, FN-014-04).
public class PlatformTenantSupplementTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 29, 3, 0, 0, TimeSpan.Zero);

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => T0;
    }

    private sealed class Account : ICurrentAccount
    {
        public bool IsAuthenticated => true;
        public bool IsSuperAdmin { get; set; }
        public Guid? AccountId { get; } = Guid.NewGuid();
        public Guid? TenantId { get; set; }
        public Guid? CompanyId => null;
        public IReadOnlyCollection<string> Roles => Array.Empty<string>();
        public IReadOnlyCollection<string> Permissions => Array.Empty<string>();
        public bool HasPermission(string permission) => true;
    }

    private sealed class AllowAll : ITenantAccessAuthorizer
    {
        public void EnsureTenantAccess(Guid tenantId, string permissionCode) { }
    }

    /// <summary>Kho giả cho một hiệp hội: WriteAsync chạy công việc trên đơn vị ghi đã khóa.</summary>
    private sealed class Repository(Tenant tenant, TenantProfile profile) : ITenantChangeRequestRepository, ITenantChangeUnit
    {
        public List<TenantChangeRequest> Requests { get; } = new();
        public List<object> Added { get; } = new();
        public int Attachments { get; set; }
        public Tenant Tenant { get; } = tenant;
        public TenantProfile Profile { get; } = profile;

        public Task<IReadOnlyList<TenantChangeRequest>> ListAsync(Guid? tenantId, TenantChangeRequestStatus? status, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TenantChangeRequest>>(Requests);
        public Task<TenantChangeRequest?> FindAsync(Guid requestId, CancellationToken ct) => Task.FromResult(Requests.FirstOrDefault(x => x.RequestId == requestId));
        public Task<IReadOnlyList<TenantChangeAttachmentInfo>> AttachmentsAsync(TenantChangeRequest request, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TenantChangeAttachmentInfo>>(Array.Empty<TenantChangeAttachmentInfo>());
        public Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId, CancellationToken ct) => Task.FromResult<TenantChangeAttachment?>(null);
        public Task<IReadOnlyList<TenantProfileChange>> ProfileChangesAsync(Guid tenantId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<TenantProfileChange>>(Added.OfType<TenantProfileChange>().ToList());
        public Task<IReadOnlyDictionary<Guid, string>> TenantNamesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
        public Task<TenantCurrentValues> CurrentAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(new TenantCurrentValues(Tenant.LegalName,
            Profile.DisplayName, Profile.ShortName, Profile.ContactEmail, Profile.ContactPhone, Profile.AddressText, Tenant.Status.ToString()));
        public Task<T> WriteAsync<T>(Guid tenantId, bool requireOperational, Func<ITenantChangeUnit, Task<T>> work, CancellationToken ct) => work(this);

        public Task<TenantChangeRequest?> RequestAsync(Guid requestId) => Task.FromResult(Requests.FirstOrDefault(x => x.RequestId == requestId));
        public Task<bool> HasOpenRequestAsync() => Task.FromResult(Requests.Any(x => TenantChangeStatuses.Open.Contains(x.Status)));
        public Task<int> AttachmentCountAsync(Guid requestId) => Task.FromResult(Attachments);
        public Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId) => Task.FromResult<TenantChangeAttachment?>(null);
        public void Add(object entity) { Added.Add(entity); if (entity is TenantChangeRequest r) Requests.Add(r); }
        public void Remove(object entity) => Added.Remove(entity);
    }

    private static (TenantChangeRequestService Service, Repository Repo, Account Account, Guid TenantId) ChangeFixture(bool superAdmin = false)
    {
        var tenantId = Guid.NewGuid();
        var tenant = Tenant.CreatePending(tenantId, "HHDN_HN", "Hiep hoi doanh nghiep Ha Noi", Guid.NewGuid(), T0.AddDays(-30));
        tenant.StartProvisioning(T0.AddDays(-30));
        tenant.Activate(T0.AddDays(-30));
        var profile = TenantProfile.CreateInitial(tenantId, "HHDN Hà Nội", "HHDN", "lienhe@hhdn.vn", "0241234567", "Hà Nội", T0.AddDays(-30));
        var repo = new Repository(tenant, profile);
        var account = new Account { IsSuperAdmin = superAdmin, TenantId = superAdmin ? null : tenantId };
        return (new TenantChangeRequestService(repo, new AllowAll(), account, new FixedClock(), null!, null!), repo, account, tenantId);
    }

    private static TenantChangeRequest Seed(Repository repo, Guid tenantId, TenantChangeRequestStatus status, string? legal = null, string? display = "HHDN Thủ đô")
    {
        var request = new TenantChangeRequest
        {
            RequestId = Guid.NewGuid(),
            TenantId = tenantId,
            Status = status,
            Reason = "Đổi tên theo quyết định đại hội",
            ProposedLegalName = legal,
            ProposedDisplayName = display,
            RequestedByAccountId = Guid.NewGuid(),
            CreatedAt = T0.AddDays(-1),
            UpdatedAt = T0.AddDays(-1),
            Version = 2
        };
        repo.Requests.Add(request);
        return request;
    }

    // ---------- FN-012-01 Tạo hiệp hội và bổ nhiệm AA ----------

    [Fact(DisplayName = "FN-012-01-TC04: SA tạo hiệp hội mới ở trạng thái PENDING")]
    public void FN012_01_TC04_Tenant_CreatePending_Valid_Pending()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HHDN_DN", "Hiep hoi doanh nghiep Da Nang", Guid.NewGuid(), T0);

        Assert.Equal(TenantStatus.PENDING, tenant.Status);
        Assert.Equal("HHDN_DN", tenant.TenantCode);
        Assert.Equal("Hiep hoi doanh nghiep Da Nang", tenant.LegalName);
        Assert.Equal(1, tenant.Version);
    }

    [Fact(DisplayName = "FN-012-01-TC05: Tạo hiệp hội thiếu mã hoặc mã dài 51 ký tự")]
    public void FN012_01_TC05_Tenant_CreatePending_InvalidCode_Throws()
    {
        Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(Guid.NewGuid(), "  ", "Hiep hoi", Guid.NewGuid(), T0));
        Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(Guid.NewGuid(), new string('C', 51), "Hiep hoi", Guid.NewGuid(), T0));
        Assert.Equal(50, Tenant.CreatePending(Guid.NewGuid(), new string('C', 50), "Hiep hoi", Guid.NewGuid(), T0).TenantCode.Length);
    }

    // ---------- FN-014-02 Lập, sửa và nộp yêu cầu thay đổi ----------

    [Fact(DisplayName = "FN-014-02-TC02: AA lập yêu cầu đổi tên hiển thị")]
    public async Task FN014_02_TC02_ChangeRequest_Create_DisplayName_AwaitingTenant()
    {
        var (service, repo, account, tenantId) = ChangeFixture();

        var view = await service.CreateAsync(tenantId, new TenantChangeRequestInput("Đổi tên theo nghị quyết đại hội 2026",
            DisplayName: "HHDN Thủ đô", ContactEmail: "lienhe@hhdn.vn"), CancellationToken.None);

        var request = view.Request;
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, request.Status);
        Assert.Equal("HHDN Thủ đô", request.ProposedDisplayName);
        Assert.Null(request.ProposedContactEmail); // trùng giá trị hiện tại nên không đề xuất
        Assert.Equal("HHDN Hà Nội", repo.Profile.DisplayName); // chưa đổi trước khi SA duyệt
    }

    [Fact(DisplayName = "FN-014-02-TC03: Yêu cầu không có giá trị nào khác hiện tại")]
    public async Task FN014_02_TC03_ChangeRequest_Create_NoDifference_Throws()
    {
        var (service, repo, account, tenantId) = ChangeFixture();

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(tenantId,
            new TenantChangeRequestInput("Cap nhat thong tin lien he", DisplayName: "HHDN Hà Nội"), CancellationToken.None));

        Assert.Equal("CHANGE_REQUEST_EMPTY", ex.Code);
        Assert.Empty(repo.Requests);
    }

    [Fact(DisplayName = "FN-014-02-TC04: Nộp yêu cầu đổi tên pháp lý chưa đính kèm chứng từ")]
    public async Task FN014_02_TC04_ChangeRequest_Submit_LegalNameWithoutDocument_Throws()
    {
        var (service, repo, account, tenantId) = ChangeFixture();
        var request = Seed(repo, tenantId, TenantChangeRequestStatus.AWAITING_TENANT, legal: "Hiep hoi doanh nghiep Thu do");

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.SubmitAsync(tenantId, request.RequestId, new TenantChangeVersion(2), CancellationToken.None));

        Assert.Equal("LEGAL_CHANGE_DOCUMENT_REQUIRED", ex.Code);
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, request.Status);
    }

    [Fact(DisplayName = "FN-014-02-TC05: Nộp yêu cầu đổi tên pháp lý có chứng từ")]
    public async Task FN014_02_TC05_ChangeRequest_Submit_WithDocument_Submitted()
    {
        var (service, repo, account, tenantId) = ChangeFixture();
        var request = Seed(repo, tenantId, TenantChangeRequestStatus.AWAITING_TENANT, legal: "Hiep hoi doanh nghiep Thu do");
        repo.Attachments = 1;

        await service.SubmitAsync(tenantId, request.RequestId, new TenantChangeVersion(2), CancellationToken.None);

        Assert.Equal(TenantChangeRequestStatus.SUBMITTED, request.Status);
        Assert.Equal(T0, request.SubmittedAt);
        Assert.Equal(3, request.Version);
    }

    // ---------- FN-014-03 Thu hồi hoặc hủy yêu cầu hợp lệ ----------

    [Fact(DisplayName = "FN-014-03-TC02: Thu hồi yêu cầu đã nộp về để sửa")]
    public async Task FN014_03_TC02_ChangeRequest_Recall_Submitted_AwaitingTenant()
    {
        var (service, repo, account, tenantId) = ChangeFixture();
        var request = Seed(repo, tenantId, TenantChangeRequestStatus.SUBMITTED);

        await service.RecallAsync(tenantId, request.RequestId, new TenantChangeVersion(2), CancellationToken.None);

        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, request.Status);
    }

    [Fact(DisplayName = "FN-014-03-TC03: Hủy yêu cầu đang mở")]
    public async Task FN014_03_TC03_ChangeRequest_Cancel_Open_Cancelled()
    {
        var (service, repo, account, tenantId) = ChangeFixture();
        var request = Seed(repo, tenantId, TenantChangeRequestStatus.AWAITING_TENANT);

        await service.CancelAsync(tenantId, request.RequestId, new TenantChangeVersion(2), CancellationToken.None);

        Assert.Equal(TenantChangeRequestStatus.CANCELLED, request.Status);
    }

    [Fact(DisplayName = "FN-014-03-TC04: Hủy yêu cầu đã được duyệt")]
    public async Task FN014_03_TC04_ChangeRequest_Cancel_Approved_Throws()
    {
        var (service, repo, account, tenantId) = ChangeFixture();
        var request = Seed(repo, tenantId, TenantChangeRequestStatus.APPROVED);

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            service.CancelAsync(tenantId, request.RequestId, new TenantChangeVersion(2), CancellationToken.None));

        Assert.Equal("INVALID_CHANGE_REQUEST_TRANSITION", ex.Code);
        Assert.Equal(TenantChangeRequestStatus.APPROVED, request.Status);
    }

    // ---------- FN-014-04 Xét duyệt hoặc yêu cầu bổ sung ----------

    [Fact(DisplayName = "FN-014-04-TC02: SA duyệt yêu cầu đổi tên hiển thị")]
    public async Task FN014_04_TC02_ChangeRequest_Approve_AppliesProfileAndHistory()
    {
        var (service, repo, account, tenantId) = ChangeFixture(superAdmin: true);
        var request = Seed(repo, tenantId, TenantChangeRequestStatus.SUBMITTED);

        await service.ApproveAsync(request.RequestId, new TenantChangeDecision(2), CancellationToken.None);

        Assert.Equal(TenantChangeRequestStatus.APPROVED, request.Status);
        Assert.Equal(T0, request.DecidedAt);
        Assert.Equal("HHDN Thủ đô", repo.Profile.DisplayName);
        var change = Assert.Single(repo.Added.OfType<TenantProfileChange>());
        Assert.Equal("DISPLAY_NAME", change.Field);
        Assert.Equal("HHDN Hà Nội", change.OldValue);
    }

    [Fact(DisplayName = "FN-014-04-TC03: SA yêu cầu bổ sung thông tin")]
    public async Task FN014_04_TC03_ChangeRequest_RequestMoreInfo_ReturnsToTenant()
    {
        var (service, repo, account, tenantId) = ChangeFixture(superAdmin: true);
        var request = Seed(repo, tenantId, TenantChangeRequestStatus.SUBMITTED);

        await service.RequestMoreInfoAsync(request.RequestId, new TenantChangeDecision(2, "Bổ sung biên bản đại hội"), CancellationToken.None);

        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, request.Status);
        Assert.Equal("Bổ sung biên bản đại hội", request.DecisionReason);
        Assert.Null(request.DecidedAt);
        Assert.Equal("HHDN Hà Nội", repo.Profile.DisplayName);
    }

    [Fact(DisplayName = "FN-014-04-TC04: Từ chối với lý do ngắn hơn 5 ký tự")]
    public async Task FN014_04_TC04_ChangeRequest_Reject_ShortReason_Throws()
    {
        var (service, repo, account, tenantId) = ChangeFixture(superAdmin: true);
        var request = Seed(repo, tenantId, TenantChangeRequestStatus.SUBMITTED);

        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() =>
            service.RejectAsync(request.RequestId, new TenantChangeDecision(2, "Sai"), CancellationToken.None));

        Assert.Equal("DECISION_REASON_REQUIRED", ex.Code);
        // Lỗi ném ra trước khi ghi quyết định: DecidedAt/Version chưa đổi, transaction thật không được commit.
        Assert.Null(request.DecidedAt);
        Assert.Equal(2, request.Version);
    }

    [Fact(DisplayName = "FN-014-04-TC05: AA tự duyệt yêu cầu của hiệp hội mình")]
    public async Task FN014_04_TC05_ChangeRequest_Approve_ByAssociationAdmin_Forbidden()
    {
        var (service, repo, account, tenantId) = ChangeFixture(superAdmin: false);
        var request = Seed(repo, tenantId, TenantChangeRequestStatus.SUBMITTED);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.ApproveAsync(request.RequestId, new TenantChangeDecision(2), CancellationToken.None));

        Assert.Equal(TenantChangeRequestStatus.SUBMITTED, request.Status);
        Assert.Equal("HHDN Hà Nội", repo.Profile.DisplayName);
    }
}
