using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using BizConnect.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

/// <summary>FN-014 association profile/branding, change requests and legal reverification.</summary>
public sealed partial class ProfileAndChangeTests
{
    private readonly Tenant _tenant = Seed.ActiveTenant();
    private readonly TenantProfile _profile;
    private readonly FixedClock _clock = new();
    private readonly MemoryFileStorage _files = new();
    private readonly WorkspaceRepository _workspace;
    private readonly ChangeRequestStore _changes;

    public ProfileAndChangeTests()
    {
        _profile = Seed.Profile(_tenant.TenantId);
        _workspace = new WorkspaceRepository(_tenant, _profile);
        _changes = new ChangeRequestStore(_tenant, _profile);
    }

    private TestAccount Aa() => TestAccount.Association(_tenant.TenantId, TenantPermissions.ProfileRead, TenantPermissions.ProfileUpdate,
        TenantPermissions.BrandingRead, TenantPermissions.BrandingUpdate);
    private TenantWorkspaceService Workspace(TestAccount account, OpenGate? gate = null)
        => new(_workspace, new TenantAccessAuthorizer(account), _clock, gate ?? new OpenGate(), account);
    private TenantBrandingImageService Images(TestAccount account)
        => new(_workspace, new TenantAccessAuthorizer(account), new OpenGate(), account, _files, _clock, NullLogger<TenantBrandingImageService>.Instance);
    private TenantChangeRequestService Changes(TestAccount account)
        => new(_changes, new TenantAccessAuthorizer(account), account, _clock, _files, new DocumentCatalog());

    // FN-014-01 Update permitted information and branding
    [Fact, UnitCase("FN-014-01", "UTCID01", "N", Pre = "AA with TENANT_PROFILE_UPDATE; association operational", Input = "description='Mo ta moi'",
        Return = "Description saved; protected name/contact unchanged")]
    public async Task FN014_01_UTCID01_UpdateDescription()
    {
        var view = await Workspace(Aa()).UpdateProfileAsync(_tenant.TenantId, new UpdateTenantProfileRequest("Mo ta moi"), default);
        Assert.Equal("Mo ta moi", view.Description);
        Assert.Equal("HHDN Hà Nội", view.DisplayName);
    }

    [Fact, UnitCase("FN-014-01", "UTCID02", "A", Pre = "Staff without TENANT_BRANDING_UPDATE", Input = "primaryColor=#1A56DB",
        Return = "Branding unchanged", Exception = "ForbiddenException")]
    public async Task FN014_01_UTCID02_UpdateBranding_WithoutPermission_Forbidden()
    {
        var staff = TestAccount.Association(_tenant.TenantId, TenantPermissions.BrandingRead);
        await Assert.ThrowsAsync<ForbiddenException>(() => Workspace(staff).UpdateBrandingAsync(_tenant.TenantId,
            new UpdateTenantBrandingRequest(null, null, "#1A56DB", null), default));
    }

    [Fact, UnitCase("FN-014-01", "UTCID03", "A", Pre = "AA with branding permission", Input = "primaryColor=blue (not #RRGGBB)",
        Return = "Branding unchanged", Exception = "ApplicationValidationException")]
    public async Task FN014_01_UTCID03_UpdateBranding_InvalidColor_Rejected()
        => await Assert.ThrowsAsync<ApplicationValidationException>(() => Workspace(Aa()).UpdateBrandingAsync(_tenant.TenantId,
            new UpdateTenantBrandingRequest(null, null, "blue", null), default));

    [Fact, UnitCase("FN-014-01", "UTCID04", "N", Pre = "AA with branding permission; no logo yet", Input = "upload PNG logo (40 bytes)",
        Return = "Logo stored; LogoUrl set; content type image/png")]
    public async Task FN014_01_UTCID04_UploadLogo_Png()
    {
        var view = await Images(Aa()).UploadAsync(_tenant.TenantId, favicon: false, Seed.Png(), FixedClock.T0.AddDays(-1), default);
        Assert.NotNull(view.LogoUrl);
        Assert.Equal("image/png", _workspace.Branding!.LogoContentType);
        Assert.Single(_files.Objects);
    }

    [Fact, UnitCase("FN-014-01", "UTCID05", "B", Pre = "Favicon max 512 KB", Input = "favicon PNG of 512 KB + 1 byte",
        Return = "Nothing stored", Exception = "ApplicationValidationException BRANDING_IMAGE_SIZE_INVALID")]
    public async Task FN014_01_UTCID05_UploadFavicon_TooLarge_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() =>
            Images(Aa()).UploadAsync(_tenant.TenantId, favicon: true, Seed.Png(TenantBrandingImageService.FaviconMaximumBytes + 1), FixedClock.T0, default));
        Assert.Equal("BRANDING_IMAGE_SIZE_INVALID", ex.Code);
        Assert.Empty(_files.Objects);
    }

    [Fact, UnitCase("FN-014-01", "UTCID06", "N", Pre = "Logo L1 stored", Input = "replace with logo L2, then delete",
        Return = "L1 object removed on replace; L2 removed on delete; LogoUrl null")]
    public async Task FN014_01_UTCID06_ReplaceAndDeleteLogo()
    {
        var images = Images(Aa());
        await images.UploadAsync(_tenant.TenantId, false, Seed.Png(), FixedClock.T0, default);
        await images.UploadAsync(_tenant.TenantId, false, Seed.Png(48), FixedClock.T0, default);
        Assert.Single(_files.Objects);
        var view = await images.DeleteAsync(_tenant.TenantId, false, FixedClock.T0, default);
        Assert.Null(view.LogoUrl);
        Assert.Empty(_files.Objects);
    }

    [Fact, UnitCase("FN-014-01", "UTCID07", "A", Pre = "Association suspended (not operational)", Input = "update description",
        Return = "Profile unchanged", Exception = "ConflictException TENANT_NOT_OPERATIONAL")]
    public async Task FN014_01_UTCID07_UpdateWhileNotOperational_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ConflictException>(() => Workspace(Aa(), new OpenGate { Closed = true })
            .UpdateProfileAsync(_tenant.TenantId, new UpdateTenantProfileRequest("x"), default));
        Assert.Equal("TENANT_NOT_OPERATIONAL", ex.Code);
    }

    // FN-014-02 Create, edit and submit a change request
    [Fact, UnitCase("FN-014-02", "UTCID01", "N", Pre = "No open change request", Input = "reason='Cap nhat ten theo dai hoi'; displayName='HHDN Thủ đô'",
        Return = "Request AWAITING_TENANT; profile not changed until SA approves")]
    public async Task FN014_02_UTCID01_CreateChangeRequest()
    {
        var view = await Changes(Aa()).CreateAsync(_tenant.TenantId, new TenantChangeRequestInput("Cap nhat ten theo dai hoi", DisplayName: "HHDN Thủ đô"), default);
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, _changes.Requests.Single().Status);
        Assert.Equal("HHDN Hà Nội", _profile.DisplayName);
        Assert.NotNull(view);
    }

    [Fact, UnitCase("FN-014-02", "UTCID02", "A", Pre = "No open change request", Input = "displayName equal to the current name",
        Return = "No request", Exception = "ConflictException CHANGE_REQUEST_EMPTY")]
    public async Task FN014_02_UTCID02_CreateWithoutChange_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ConflictException>(() => Changes(Aa()).CreateAsync(_tenant.TenantId,
            new TenantChangeRequestInput("Cap nhat thong tin lien he", DisplayName: "HHDN Hà Nội"), default));
        Assert.Equal("CHANGE_REQUEST_EMPTY", ex.Code);
    }

    [Fact, UnitCase("FN-014-02", "UTCID03", "A", Pre = "Request proposes a new legal name, no attachment", Input = "submit version=2",
        Return = "Still AWAITING_TENANT", Exception = "ConflictException LEGAL_CHANGE_DOCUMENT_REQUIRED")]
    public async Task FN014_02_UTCID03_SubmitLegalChangeWithoutEvidence_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.AWAITING_TENANT, legal: "Hiep hoi doanh nghiep Thu do");
        var ex = await Assert.ThrowsAsync<ConflictException>(() => Changes(Aa()).SubmitAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(2), default));
        Assert.Equal("LEGAL_CHANGE_DOCUMENT_REQUIRED", ex.Code);
    }

    [Fact, UnitCase("FN-014-02", "UTCID04", "N", Pre = "Legal-name request with 1 attachment", Input = "submit version=2",
        Return = "Status SUBMITTED; SubmittedAt=T0; version 3")]
    public async Task FN014_02_UTCID04_SubmitWithEvidence()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.AWAITING_TENANT, legal: "Hiep hoi doanh nghiep Thu do");
        _changes.Attachments = 1;
        await Changes(Aa()).SubmitAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(2), default);
        Assert.Equal(TenantChangeRequestStatus.SUBMITTED, request.Status);
        Assert.Equal(3, request.Version);
    }

    [Fact, UnitCase("FN-014-02", "UTCID05", "A", Pre = "Change request open", Input = "upload evidence without document type",
        Return = "Nothing stored", Exception = "ApplicationValidationException DOCUMENT_TYPE_REQUIRED")]
    public async Task FN014_02_UTCID05_EvidenceWithoutType_Rejected()
    {
        var pdf = System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 evidence file");
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Changes(Aa()).UploadAsync(_tenant.TenantId, Guid.NewGuid(), 1,
            "doi-ten.pdf", "application/pdf", pdf, default, documentType: null));
        Assert.Equal("DOCUMENT_TYPE_REQUIRED", ex.Code);
    }

    [Fact, UnitCase("FN-014-02", "UTCID06", "B", Pre = "Reason min 10 characters", Input = "reason='Doi ten 9' (9 chars)",
        Return = "No request", Exception = "ApplicationValidationException CHANGE_REQUEST_REASON_REQUIRED")]
    public async Task FN014_02_UTCID06_ReasonTooShort_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Changes(Aa()).CreateAsync(_tenant.TenantId,
            new TenantChangeRequestInput("Doi ten 9", DisplayName: "HHDN Thủ đô"), default));
        Assert.Equal("CHANGE_REQUEST_REASON_REQUIRED", ex.Code);
    }

    // FN-014-03 Withdraw or cancel a valid request
    [Fact, UnitCase("FN-014-03", "UTCID01", "N", Pre = "Request SUBMITTED, version 2", Input = "recall version=2",
        Return = "Back to AWAITING_TENANT for editing")]
    public async Task FN014_03_UTCID01_RecallSubmitted()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        await Changes(Aa()).RecallAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(2), default);
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, request.Status);
    }

    [Fact, UnitCase("FN-014-03", "UTCID02", "N", Pre = "Request AWAITING_TENANT", Input = "cancel version=2",
        Return = "Status CANCELLED")]
    public async Task FN014_03_UTCID02_CancelOpen()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.AWAITING_TENANT);
        await Changes(Aa()).CancelAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(2), default);
        Assert.Equal(TenantChangeRequestStatus.CANCELLED, request.Status);
    }

    [Fact, UnitCase("FN-014-03", "UTCID03", "A", Pre = "Request APPROVED", Input = "cancel version=2",
        Return = "Status APPROVED", Exception = "ConflictException INVALID_CHANGE_REQUEST_TRANSITION")]
    public async Task FN014_03_UTCID03_CancelApproved_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.APPROVED);
        var ex = await Assert.ThrowsAsync<ConflictException>(() => Changes(Aa()).CancelAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(2), default));
        Assert.Equal("INVALID_CHANGE_REQUEST_TRANSITION", ex.Code);
    }

    [Fact, UnitCase("FN-014-03", "UTCID04", "B", Pre = "Request version is 2", Input = "cancel version=1 (stale)",
        Return = "Status unchanged", Exception = "ConflictException")]
    public async Task FN014_03_UTCID04_CancelStaleVersion_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.AWAITING_TENANT);
        await Assert.ThrowsAsync<ConflictException>(() => Changes(Aa()).CancelAsync(_tenant.TenantId, request.RequestId, new TenantChangeVersion(1), default));
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, request.Status);
    }

    // FN-014-04 Review or request more information (SA)
    [Fact, UnitCase("FN-014-04", "UTCID01", "N", Pre = "Request SUBMITTED to rename to 'HHDN Thủ đô'", Input = "SA approve version=2",
        Return = "APPROVED; profile display name changed; history row DISPLAY_NAME recorded")]
    public async Task FN014_04_UTCID01_Approve_AppliesChange()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        await Changes(TestAccount.SuperAdmin()).ApproveAsync(request.RequestId, new TenantChangeDecision(2), default);
        Assert.Equal(TenantChangeRequestStatus.APPROVED, request.Status);
        Assert.Equal("HHDN Thủ đô", _profile.DisplayName);
        Assert.Equal("DISPLAY_NAME", Assert.Single(_changes.Added.OfType<TenantProfileChange>()).Field);
    }

    [Fact, UnitCase("FN-014-04", "UTCID02", "N", Pre = "Request SUBMITTED", Input = "request more info; reason='Bổ sung biên bản đại hội'",
        Return = "Back to AWAITING_TENANT with reason; profile unchanged")]
    public async Task FN014_04_UTCID02_RequestMoreInfo()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        await Changes(TestAccount.SuperAdmin()).RequestMoreInfoAsync(request.RequestId, new TenantChangeDecision(2, "Bổ sung biên bản đại hội"), default);
        Assert.Equal(TenantChangeRequestStatus.AWAITING_TENANT, request.Status);
        Assert.Equal("HHDN Hà Nội", _profile.DisplayName);
    }

    [Fact, UnitCase("FN-014-04", "UTCID03", "B", Pre = "Reject reason min 5 chars", Input = "reject; reason='Sai' (3 chars)",
        Return = "Status SUBMITTED", Exception = "ApplicationValidationException DECISION_REASON_REQUIRED")]
    public async Task FN014_04_UTCID03_RejectShortReason_Rejected()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Changes(TestAccount.SuperAdmin()).RejectAsync(request.RequestId, new TenantChangeDecision(2, "Sai"), default));
        Assert.Equal("DECISION_REASON_REQUIRED", ex.Code);
    }

    [Fact, UnitCase("FN-014-04", "UTCID04", "A", Pre = "Actor is the association's own AA", Input = "approve own request",
        Return = "Status SUBMITTED; profile unchanged", Exception = "ForbiddenException")]
    public async Task FN014_04_UTCID04_AssociationCannotApprove()
    {
        var request = _changes.Seed(TenantChangeRequestStatus.SUBMITTED);
        await Assert.ThrowsAsync<ForbiddenException>(() => Changes(Aa()).ApproveAsync(request.RequestId, new TenantChangeDecision(2), default));
        Assert.Equal("HHDN Hà Nội", _profile.DisplayName);
    }

    // FN-014-05 Request reverification of the legal dossier
    private static AssociationVerificationService Legal(bool superAdmin) => new(null!, superAdmin ? TestAccount.SuperAdmin() : new TestAccount(),
        new AllowAllAccess(), new FixedClock(), null!, new DocumentCatalog());
    private sealed class AllowAllAccess : ITenantAccessAuthorizer { public void EnsureTenantAccess(Guid tenantId, string permissionCode) { } }
    private static Task Reverify(AssociationVerificationService service, string[] types, int days, string reason = "Cập nhật nhiệm kỳ mới")
        => service.OpenReverificationAsync(Guid.NewGuid(), new AssociationReverificationRequest { DocumentTypes = types, DueDays = days, Reason = reason }, default);

    [Fact, UnitCase("FN-014-05", "UTCID01", "A", Pre = "SA requests reverification", Input = "documentTypes=[] (none)",
        Return = "No request", Exception = "ApplicationValidationException LEGAL_DOCUMENT_TYPES_INVALID")]
    public async Task FN014_05_UTCID01_NoTypes_Rejected()
        => Assert.Equal("LEGAL_DOCUMENT_TYPES_INVALID", (await Assert.ThrowsAsync<ApplicationValidationException>(() => Reverify(Legal(true), [], 14))).Code);

    [Fact, UnitCase("FN-014-05", "UTCID02", "A", Pre = "SA requests reverification", Input = "documentTypes=[CHARTER, CHARTER]",
        Return = "No request", Exception = "ApplicationValidationException LEGAL_DOCUMENT_TYPES_INVALID")]
    public async Task FN014_05_UTCID02_DuplicateTypes_Rejected()
        => Assert.Equal("LEGAL_DOCUMENT_TYPES_INVALID", (await Assert.ThrowsAsync<ApplicationValidationException>(() => Reverify(Legal(true), ["CHARTER", "CHARTER"], 14))).Code);

    [Fact, UnitCase("FN-014-05", "UTCID03", "B", Pre = "Deadline 1–90 days", Input = "dueDays=91",
        Return = "No request", Exception = "ApplicationValidationException LEGAL_DUE_DAYS_INVALID")]
    public async Task FN014_05_UTCID03_DueDaysOverLimit_Rejected()
        => Assert.Equal("LEGAL_DUE_DAYS_INVALID", (await Assert.ThrowsAsync<ApplicationValidationException>(() => Reverify(Legal(true), ["CHARTER"], 91))).Code);

    [Fact, UnitCase("FN-014-05", "UTCID04", "A", Pre = "Type not shown to associations", Input = "documentTypes=[BUSINESS_REGISTRATION_CERTIFICATE]",
        Return = "No request", Exception = "ConflictException DOCUMENT_TYPE_NOT_ACTIVE")]
    public async Task FN014_05_UTCID04_UnknownType_Rejected()
        => Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", (await Assert.ThrowsAsync<ConflictException>(() => Reverify(Legal(true), ["BUSINESS_REGISTRATION_CERTIFICATE"], 14))).Code);

    [Fact, UnitCase("FN-014-05", "UTCID05", "A", Pre = "Actor is not Super Admin", Input = "documentTypes=[CHARTER]; dueDays=14",
        Return = "No request", Exception = "ForbiddenException")]
    public async Task FN014_05_UTCID05_NotSuperAdmin_Forbidden()
        => await Assert.ThrowsAsync<ForbiddenException>(() => Reverify(Legal(false), ["CHARTER"], 14));

    [Fact, UnitCase("FN-014-05", "UTCID06", "B", Pre = "Reverification NEED_MORE_INFO due exactly at T0", Input = "IsOverdue(T0)",
        Return = "true (deadline reached, SA may suspend)")]
    public void FN014_05_UTCID06_OverdueAtDeadline()
        => Assert.True(new AssociationVerification { Status = AssociationVerificationStatus.NEED_MORE_INFO, DueAt = FixedClock.T0 }.IsOverdue(FixedClock.T0));
}
