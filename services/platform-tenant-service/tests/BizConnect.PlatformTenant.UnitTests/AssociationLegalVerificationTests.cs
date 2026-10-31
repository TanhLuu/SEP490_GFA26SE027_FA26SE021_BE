using System.Text;
using BizConnect.PlatformTenant.API.Integration;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

/// <summary>Association legal dossier: rules checked before any database write (the locked writes are integration-tested).</summary>
public class AssociationLegalVerificationTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 31, 3, 0, 0, TimeSpan.Zero);
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7 legal dossier");

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => T0;
    }

    private sealed class Account(bool superAdmin) : ICurrentAccount
    {
        public bool IsAuthenticated => true;
        public bool IsSuperAdmin { get; } = superAdmin;
        public Guid? AccountId { get; } = Guid.NewGuid();
        public Guid? TenantId => null;
        public IReadOnlyCollection<string> Roles => Array.Empty<string>();
        public IReadOnlyCollection<string> Permissions => Array.Empty<string>();
        public bool HasPermission(string permission) => true;
    }

    private sealed class AllowAll : ITenantAccessAuthorizer
    {
        public void EnsureTenantAccess(Guid tenantId, string permissionCode) { }
    }

    private sealed class Catalog : IAssociationDocumentCatalog
    {
        public Task<IReadOnlyList<AssociationDocumentType>> ListAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<AssociationDocumentType>>([
                new("ESTABLISHMENT", "Quyết định thành lập", null, true),
                new("CHARTER", "Điều lệ hiệp hội", null, false)]);
    }

    private static AssociationVerificationService Service(bool superAdmin = false) =>
        new(null!, new Account(superAdmin), new AllowAll(), new Clock(), null!, new Catalog());

    [Fact(DisplayName = "LEGAL-TC01: Trạng thái mở, được sửa và quá hạn của hồ sơ pháp lý")]
    public void Dossier_state_flags()
    {
        var draft = new AssociationVerification { Status = AssociationVerificationStatus.DRAFT, DueAt = T0.AddDays(-1) };
        var submitted = new AssociationVerification { Status = AssociationVerificationStatus.SUBMITTED, DueAt = T0.AddDays(-1) };
        var approved = new AssociationVerification { Status = AssociationVerificationStatus.APPROVED };
        var moreInfo = new AssociationVerification { Status = AssociationVerificationStatus.NEED_MORE_INFO, DueAt = T0.AddDays(1) };

        Assert.True(draft.IsOpen && draft.IsEditable && draft.IsOverdue(T0));
        Assert.True(submitted.IsOpen);
        Assert.False(submitted.IsEditable || submitted.IsOverdue(T0)); // the platform holds it; the deadline is not the association's fault
        Assert.False(approved.IsOpen || approved.IsEditable);
        Assert.True(moreInfo.IsEditable);
        Assert.False(moreInfo.IsOverdue(T0));
    }

    [Fact(DisplayName = "LEGAL-TC02: Super Admin không nộp hồ sơ thay hiệp hội")]
    public async Task Super_admin_cannot_act_as_the_association()
    {
        var service = Service(superAdmin: true);

        Assert.Throws<ForbiddenException>(() => service.Association(Guid.NewGuid(), write: true));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.OnboardingTenantAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Theory(DisplayName = "LEGAL-TC03: Chỉ nhận PDF, PNG, JPEG đúng nội dung và tối đa 5 MB")]
    [InlineData("application/pdf", "not a pdf at all")]
    [InlineData("image/png", "%PDF-1.7 legal dossier")]
    [InlineData("text/plain", "%PDF-1.7 legal dossier")]
    public async Task Upload_rejects_wrong_or_forged_files(string mediaType, string content)
    {
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Service().UploadAsync(Guid.NewGuid(), null,
            "ESTABLISHMENT", "quyet-dinh.pdf", mediaType, Encoding.ASCII.GetBytes(content), CancellationToken.None));
        var tooLarge = await Assert.ThrowsAsync<ApplicationValidationException>(() => Service().UploadAsync(Guid.NewGuid(), null,
            "ESTABLISHMENT", "lon.pdf", "application/pdf", new byte[AssociationVerificationService.MaximumFileBytes + 1], CancellationToken.None));

        Assert.Equal("LEGAL_DOCUMENT_INVALID", ex.Code);
        Assert.Equal("LEGAL_DOCUMENT_INVALID", tooLarge.Code);
    }

    [Fact(DisplayName = "LEGAL-TC04: Không nhận loại giấy tờ SA không cho hiện với hiệp hội")]
    public async Task Upload_rejects_types_not_shown_to_associations()
    {
        var ex = await Assert.ThrowsAsync<ConflictException>(() => Service().UploadAsync(Guid.NewGuid(), null,
            "BUSINESS_REGISTRATION_CERTIFICATE", "dkdn.pdf", "application/pdf", Pdf, CancellationToken.None));

        Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", ex.Code);
    }

    [Fact(DisplayName = "LEGAL-TC05: Yêu cầu xác minh lại phải chọn 1–10 loại khác nhau, hạn 1–90 ngày và loại đang hiện cho hiệp hội")]
    public async Task Reverification_request_is_validated()
    {
        var service = Service(superAdmin: true);
        Task Open(string[] types, int days) => service.OpenReverificationAsync(Guid.NewGuid(),
            new AssociationReverificationRequest { DocumentTypes = types, DueDays = days, Reason = "Cập nhật nhiệm kỳ mới" }, CancellationToken.None);

        var empty = await Assert.ThrowsAsync<ApplicationValidationException>(() => Open([], 14));
        var duplicate = await Assert.ThrowsAsync<ApplicationValidationException>(() => Open(["CHARTER", "CHARTER"], 14));
        var late = await Assert.ThrowsAsync<ApplicationValidationException>(() => Open(["CHARTER"], 91));
        var unknown = await Assert.ThrowsAsync<ConflictException>(() => Open(["BUSINESS_REGISTRATION_CERTIFICATE"], 14));
        await Assert.ThrowsAsync<ForbiddenException>(() => Service().OpenReverificationAsync(Guid.NewGuid(),
            new AssociationReverificationRequest { DocumentTypes = ["CHARTER"], Reason = "Cập nhật nhiệm kỳ" }, CancellationToken.None));

        Assert.Equal("LEGAL_DOCUMENT_TYPES_INVALID", empty.Code);
        Assert.Equal("LEGAL_DOCUMENT_TYPES_INVALID", duplicate.Code);
        Assert.Equal("LEGAL_DUE_DAYS_INVALID", late.Code);
        Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", unknown.Code);
    }

    [Fact(DisplayName = "LEGAL-TC06: File đính kèm yêu cầu thay đổi hồ sơ phải chọn loại giấy tờ của hiệp hội")]
    public async Task Change_request_evidence_needs_an_association_type()
    {
        var service = new TenantChangeRequestService(null!, new AllowAll(), new Account(false), new Clock(), null!, new Catalog());

        var missing = await Assert.ThrowsAsync<ApplicationValidationException>(() => service.UploadAsync(Guid.NewGuid(), Guid.NewGuid(), 1,
            "doi-ten.pdf", "application/pdf", Pdf, CancellationToken.None, documentType: null));
        var unknown = await Assert.ThrowsAsync<ConflictException>(() => service.UploadAsync(Guid.NewGuid(), Guid.NewGuid(), 1,
            "doi-ten.pdf", "application/pdf", Pdf, CancellationToken.None, documentType: "EVIDENCE"));

        Assert.Equal("DOCUMENT_TYPE_REQUIRED", missing.Code);
        Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", unknown.Code);
    }

    [Fact(DisplayName = "LEGAL-TC07: Không đọc được danh mục giấy tờ thì từ chối, không đoán danh mục")]
    public async Task Catalog_fails_closed()
    {
        var unconfigured = new AssociationDocumentCatalogClient(new HttpClient(), new HttpContextAccessor(),
            new ConfigurationBuilder().Build());
        var signedOut = new AssociationDocumentCatalogClient(new HttpClient(), new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
                { ["PlatformIntegration:CompanyBaseUrl"] = "https://127.0.0.1:1/" }).Build());

        await Assert.ThrowsAsync<ServiceUnavailableException>(() => unconfigured.ListAsync(CancellationToken.None));
        await Assert.ThrowsAsync<ForbiddenException>(() => signedOut.ListAsync(CancellationToken.None));
    }
}
