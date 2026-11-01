using System.Text;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

/// <summary>Additional FN-014 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class ProfileAndChangeTests
{
    private static async Task<string> Invalid(Func<Task> action) => (await Assert.ThrowsAsync<ApplicationValidationException>(action)).Code;
    private static async Task<string> Conflict(Func<Task> action) => (await Assert.ThrowsAsync<ConflictException>(action)).Code;
    private static readonly byte[] Jpeg = [255, 216, 255, 224, 0, 16, 74, 70, 73, 70, 0, 1, 1, 0, 0, 1];
    private static readonly byte[] EvidencePdf = Encoding.ASCII.GetBytes("%PDF-1.7 evidence file");

    // FN-014-01
    [Fact, UnitCase("FN-014-01", "UTCID08", "A", Pre = "AA with branding permission", Input = "secondaryColor=#12345G (not hex)",
        Return = "Branding unchanged", Exception = "ApplicationValidationException")]
    public async Task FN014_01_UTCID08_SecondaryColorNotHex_Rejected()
        => await Assert.ThrowsAsync<ApplicationValidationException>(() => Workspace(Aa()).UpdateBrandingAsync(_tenant.TenantId,
            new UpdateTenantBrandingRequest(null, null, null, "#12345G"), default));

    [Fact, UnitCase("FN-014-01", "UTCID09", "B", Pre = "AA with branding permission", Input = "primaryColor=#1A56D (6 characters)",
        Return = "Branding unchanged", Exception = "ApplicationValidationException")]
    public async Task FN014_01_UTCID09_ColorTooShort_Rejected()
        => await Assert.ThrowsAsync<ApplicationValidationException>(() => Workspace(Aa()).UpdateBrandingAsync(_tenant.TenantId,
            new UpdateTenantBrandingRequest(null, null, "#1A56D", null), default));

    [Fact, UnitCase("FN-014-01", "UTCID10", "N", Pre = "AA with branding permission", Input = "primaryColor=#1A56DB; secondaryColor=#F59E0B",
        Return = "Both colors saved")]
    public async Task FN014_01_UTCID10_UpdateColors_Saved()
    {
        await Workspace(Aa()).UpdateBrandingAsync(_tenant.TenantId, new UpdateTenantBrandingRequest(null, null, "#1A56DB", "#F59E0B"), default);
        Assert.Equal("#1A56DB", _workspace.Branding!.PrimaryColor);
        Assert.Equal("#F59E0B", _workspace.Branding.SecondaryColor);
    }

    [Fact, UnitCase("FN-014-01", "UTCID11", "A", Pre = "Staff with TENANT_PROFILE_READ only", Input = "update description",
        Return = "Profile unchanged", Exception = "ForbiddenException")]
    public async Task FN014_01_UTCID11_UpdateProfile_WithoutPermission_Forbidden()
    {
        var staff = TestAccount.Association(_tenant.TenantId, TenantPermissions.ProfileRead);
        await Assert.ThrowsAsync<ForbiddenException>(() => Workspace(staff).UpdateProfileAsync(_tenant.TenantId, new UpdateTenantProfileRequest("x"), default));
    }

    [Fact, UnitCase("FN-014-01", "UTCID12", "N", Pre = "AA with branding permission", Input = "upload JPEG logo",
        Return = "Logo stored as image/jpeg")]
    public async Task FN014_01_UTCID12_UploadLogo_Jpeg()
    {
        await Images(Aa()).UploadAsync(_tenant.TenantId, favicon: false, Jpeg, FixedClock.T0, default);
        Assert.Equal("image/jpeg", _workspace.Branding!.LogoContentType);
    }

    [Fact, UnitCase("FN-014-01", "UTCID13", "A", Pre = "AA with branding permission", Input = "upload SVG text as logo",
        Return = "Nothing stored", Exception = "ApplicationValidationException BRANDING_IMAGE_TYPE_INVALID")]
    public async Task FN014_01_UTCID13_UploadLogo_Svg_Rejected()
    {
        Assert.Equal("BRANDING_IMAGE_TYPE_INVALID", await Invalid(() => Images(Aa()).UploadAsync(_tenant.TenantId, false,
            Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'></svg>"), FixedClock.T0, default)));
        Assert.Empty(_files.Objects);
    }

    [Fact, UnitCase("FN-014-01", "UTCID14", "A", Pre = "Favicon accepts PNG or ICO only", Input = "upload JPEG as favicon",
        Return = "Nothing stored", Exception = "ApplicationValidationException BRANDING_IMAGE_TYPE_INVALID")]
    public async Task FN014_01_UTCID14_UploadFavicon_Jpeg_Rejected()
        => Assert.Equal("BRANDING_IMAGE_TYPE_INVALID", await Invalid(() => Images(Aa()).UploadAsync(_tenant.TenantId, true, Jpeg, FixedClock.T0, default)));

    [Fact, UnitCase("FN-014-01", "UTCID15", "B", Pre = "Logo must be 1 byte to 2 MB", Input = "empty file (0 bytes)",
        Return = "Nothing stored", Exception = "ApplicationValidationException BRANDING_IMAGE_SIZE_INVALID")]
    public async Task FN014_01_UTCID15_UploadLogo_Empty_Rejected()
        => Assert.Equal("BRANDING_IMAGE_SIZE_INVALID", await Invalid(() => Images(Aa()).UploadAsync(_tenant.TenantId, false, [], FixedClock.T0, default)));

    [Fact, UnitCase("FN-014-01", "UTCID16", "A", Pre = "Client did not load the current branding version", Input = "upload logo without expectedUpdatedAt",
        Return = "Nothing stored", Exception = "ApplicationValidationException BRANDING_VERSION_REQUIRED")]
    public async Task FN014_01_UTCID16_UploadLogo_NoVersion_Rejected()
        => Assert.Equal("BRANDING_VERSION_REQUIRED", await Invalid(() => Images(Aa()).UploadAsync(_tenant.TenantId, false, Seed.Png(), null, default)));

    [Fact, UnitCase("FN-014-01", "UTCID17", "B", Pre = "Logo max 2 MB", Input = "PNG logo of exactly 2 MB",
        Return = "Logo stored")]
    public async Task FN014_01_UTCID17_UploadLogo_ExactlyMax_Accepted()
    {
        var view = await Images(Aa()).UploadAsync(_tenant.TenantId, false, Seed.Png(TenantBrandingImageService.LogoMaximumBytes), FixedClock.T0, default);
        Assert.NotNull(view.LogoUrl);
    }

    // FN-014-02
    [Fact, UnitCase("FN-014-02", "UTCID07", "A", Pre = "Association already has a request AWAITING_TENANT", Input = "create another request",
        Return = "No second request", Exception = "ConflictException CHANGE_REQUEST_ALREADY_OPEN")]
    public async Task FN014_02_UTCID07_SecondOpenRequest_Rejected()
    {
        _changes.Seed(TenantChangeRequestStatus.AWAITING_TENANT);
        Assert.Equal("CHANGE_REQUEST_ALREADY_OPEN", await Conflict(() => Changes(Aa()).CreateAsync(_tenant.TenantId,
            new TenantChangeRequestInput("Cap nhat ten theo dai hoi", DisplayName: "HHDN Mới"), default)));
    }

    [Fact, UnitCase("FN-014-02", "UTCID08", "A", Pre = "Request version 2", Input = "submit version=1 (stale)",
        Return = "Still AWAITING_TENANT", Exception = "ConflictException CONCURRENCY_CONFLICT")]
    public async Task FN014_02_UTCID08_SubmitStaleVersion_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.AWAITING_TENANT);
        Assert.Equal("CONCURRENCY_CONFLICT", await Conflict(() => Changes(Aa()).SubmitAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(1), default)));
    }

    [Fact, UnitCase("FN-014-02", "UTCID09", "A", Pre = "Request already SUBMITTED", Input = "submit again",
        Return = "Status SUBMITTED", Exception = "ConflictException INVALID_CHANGE_REQUEST_TRANSITION")]
    public async Task FN014_02_UTCID09_SubmitTwice_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        Assert.Equal("INVALID_CHANGE_REQUEST_TRANSITION", await Conflict(() => Changes(Aa()).SubmitAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(2), default)));
    }

    [Fact, UnitCase("FN-014-02", "UTCID10", "A", Pre = "Request without any proposed field", Input = "submit version=2",
        Return = "Still AWAITING_TENANT", Exception = "ConflictException CHANGE_REQUEST_EMPTY")]
    public async Task FN014_02_UTCID10_SubmitEmptyProposal_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.AWAITING_TENANT, display: null);
        Assert.Equal("CHANGE_REQUEST_EMPTY", await Conflict(() => Changes(Aa()).SubmitAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(2), default)));
    }

    [Fact, UnitCase("FN-014-02", "UTCID11", "A", Pre = "Actor is Super Admin", Input = "create change request for the association",
        Return = "No request", Exception = "ForbiddenException")]
    public async Task FN014_02_UTCID11_SuperAdminCreate_Forbidden()
        => await Assert.ThrowsAsync<ForbiddenException>(() => Changes(TestAccount.SuperAdmin()).CreateAsync(_tenant.TenantId,
            new TenantChangeRequestInput("Cap nhat ten theo dai hoi", DisplayName: "HHDN Mới"), default));

    [Fact, UnitCase("FN-014-02", "UTCID12", "B", Pre = "Reason min 10 characters", Input = "reason='Doi ten 10' (10 chars)",
        Return = "Request created AWAITING_TENANT")]
    public async Task FN014_02_UTCID12_ReasonAtMinimum_Accepted()
    {
        await Changes(Aa()).CreateAsync(_tenant.TenantId, new TenantChangeRequestInput("Doi ten 10", DisplayName: "HHDN Thủ đô"), default);
        Assert.Single(_changes.Requests);
    }

    [Fact, UnitCase("FN-014-02", "UTCID13", "A", Pre = "Change request open", Input = "upload evidence with type NOT_LISTED",
        Return = "Nothing stored", Exception = "ConflictException DOCUMENT_TYPE_NOT_ACTIVE")]
    public async Task FN014_02_UTCID13_EvidenceUnknownType_Rejected()
        => Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", await Conflict(() => Changes(Aa()).UploadAsync(_tenant.TenantId, Guid.NewGuid(), 1,
            "doi-ten.pdf", "application/pdf", EvidencePdf, default, documentType: "NOT_LISTED")));

    [Fact, UnitCase("FN-014-02", "UTCID14", "B", Pre = "Attachment min 12 bytes", Input = "11-byte PDF evidence",
        Return = "Nothing stored", Exception = "ApplicationValidationException ATTACHMENT_INVALID")]
    public async Task FN014_02_UTCID14_EvidenceTooSmall_Rejected()
        => Assert.Equal("ATTACHMENT_INVALID", await Invalid(() => Changes(Aa()).UploadAsync(_tenant.TenantId, Guid.NewGuid(), 1,
            "doi-ten.pdf", "application/pdf", Encoding.ASCII.GetBytes("%PDF-1.7 ab"), default, documentType: "CHARTER")));

    // FN-014-03
    [Fact, UnitCase("FN-014-03", "UTCID05", "A", Pre = "Request AWAITING_TENANT (not submitted)", Input = "recall version=2",
        Return = "Status unchanged", Exception = "ConflictException INVALID_CHANGE_REQUEST_TRANSITION")]
    public async Task FN014_03_UTCID05_RecallNotSubmitted_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.AWAITING_TENANT);
        Assert.Equal("INVALID_CHANGE_REQUEST_TRANSITION", await Conflict(() => Changes(Aa()).RecallAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(2), default)));
    }

    [Fact, UnitCase("FN-014-03", "UTCID06", "N", Pre = "Request SUBMITTED", Input = "cancel version=2",
        Return = "Status CANCELLED; version 3")]
    public async Task FN014_03_UTCID06_CancelSubmitted()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        await Changes(Aa()).CancelAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(2), default);
        Assert.Equal(TenantChangeRequestStatus.CANCELLED, request.Status);
        Assert.Equal(3, request.Version);
    }

    // FN-014-04
    [Fact, UnitCase("FN-014-04", "UTCID05", "N", Pre = "Request SUBMITTED", Input = "reject; reason='Thiếu biên bản đại hội'",
        Return = "REJECTED; profile unchanged")]
    public async Task FN014_04_UTCID05_Reject_KeepsProfile()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        await Changes(TestAccount.SuperAdmin()).RejectAsync(request.RequestId, new TenantChangeDecision(2, "Thiếu biên bản đại hội"), default);
        Assert.Equal(TenantChangeRequestStatus.REJECTED, request.Status);
        Assert.Equal("HHDN Hà Nội", _profile.DisplayName);
    }

    [Fact, UnitCase("FN-014-04", "UTCID06", "A", Pre = "Request still AWAITING_TENANT", Input = "SA approve version=2",
        Return = "Profile unchanged", Exception = "ConflictException INVALID_CHANGE_REQUEST_TRANSITION")]
    public async Task FN014_04_UTCID06_ApproveNotSubmitted_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.AWAITING_TENANT);
        Assert.Equal("INVALID_CHANGE_REQUEST_TRANSITION", await Conflict(() => Changes(TestAccount.SuperAdmin()).ApproveAsync(request.RequestId, new TenantChangeDecision(2), default)));
        Assert.Equal("HHDN Hà Nội", _profile.DisplayName);
    }

    [Fact, UnitCase("FN-014-04", "UTCID07", "A", Pre = "Request SUBMITTED, version 2", Input = "SA approve version=1 (stale)",
        Return = "Status SUBMITTED", Exception = "ConflictException CONCURRENCY_CONFLICT")]
    public async Task FN014_04_UTCID07_ApproveStaleVersion_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        Assert.Equal("CONCURRENCY_CONFLICT", await Conflict(() => Changes(TestAccount.SuperAdmin()).ApproveAsync(request.RequestId, new TenantChangeDecision(1), default)));
    }

    [Fact, UnitCase("FN-014-04", "UTCID08", "A", Pre = "Actor is the association's AA", Input = "request more info on own request",
        Return = "Status SUBMITTED", Exception = "ForbiddenException")]
    public async Task FN014_04_UTCID08_AssociationCannotRequestMoreInfo()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        await Assert.ThrowsAsync<ForbiddenException>(() => Changes(Aa()).RequestMoreInfoAsync(request.RequestId, new TenantChangeDecision(2, "Bổ sung hồ sơ"), default));
    }

    // FN-014-05
    [Fact, UnitCase("FN-014-05", "UTCID07", "B", Pre = "Deadline 1–90 days", Input = "dueDays=0",
        Return = "No request", Exception = "ApplicationValidationException LEGAL_DUE_DAYS_INVALID")]
    public async Task FN014_05_UTCID07_DueDaysZero_Rejected()
        => Assert.Equal("LEGAL_DUE_DAYS_INVALID", await Invalid(() => Reverify(Legal(true), ["CHARTER"], 0)));

    [Fact, UnitCase("FN-014-05", "UTCID08", "B", Pre = "Deadline 1–90 days", Input = "dueDays=90 with type NOT_LISTED",
        Return = "Deadline accepted; refused only for the type", Exception = "ConflictException DOCUMENT_TYPE_NOT_ACTIVE")]
    public async Task FN014_05_UTCID08_DueDaysAtMax_PassesValidation()
        => Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", await Conflict(() => Reverify(Legal(true), ["NOT_LISTED"], 90)));

    [Fact, UnitCase("FN-014-05", "UTCID09", "B", Pre = "Reason min 5 characters", Input = "reason='Kiem' (4 chars)",
        Return = "No request", Exception = "ApplicationValidationException LEGAL_REASON_REQUIRED")]
    public async Task FN014_05_UTCID09_ReasonTooShort_Rejected()
        => Assert.Equal("LEGAL_REASON_REQUIRED", await Invalid(() => Reverify(Legal(true), ["CHARTER"], 14, "Kiem")));

    [Fact, UnitCase("FN-014-05", "UTCID10", "A", Pre = "SA requests reverification", Input = "severity value 9 (undefined)",
        Return = "No request", Exception = "ApplicationValidationException INVALID_SEVERITY")]
    public async Task FN014_05_UTCID10_UnknownSeverity_Rejected()
        => Assert.Equal("INVALID_SEVERITY", await Invalid(() => Legal(true).OpenReverificationAsync(Guid.NewGuid(), new AssociationReverificationRequest
            { DocumentTypes = ["CHARTER"], DueDays = 14, Reason = "Cập nhật nhiệm kỳ mới", Severity = (AssociationVerificationSeverity)9 }, default)));

    [Fact, UnitCase("FN-014-05", "UTCID11", "B", Pre = "1 to 10 document types", Input = "11 different document types",
        Return = "No request", Exception = "ApplicationValidationException LEGAL_DOCUMENT_TYPES_INVALID")]
    public async Task FN014_05_UTCID11_TooManyTypes_Rejected()
        => Assert.Equal("LEGAL_DOCUMENT_TYPES_INVALID", await Invalid(() => Reverify(Legal(true), Enumerable.Range(1, 11).Select(i => $"T{i}").ToArray(), 14)));

    [Fact, UnitCase("FN-014-05", "UTCID12", "A", Pre = "SA requests reverification", Input = "reason containing a control character",
        Return = "No request", Exception = "ApplicationValidationException LEGAL_REASON_REQUIRED")]
    public async Task FN014_05_UTCID12_ReasonControlCharacter_Rejected()
        => Assert.Equal("LEGAL_REASON_REQUIRED", await Invalid(() => Reverify(Legal(true), ["CHARTER"], 14, "Cap nhat\u0007 nhiem ky")));
}
