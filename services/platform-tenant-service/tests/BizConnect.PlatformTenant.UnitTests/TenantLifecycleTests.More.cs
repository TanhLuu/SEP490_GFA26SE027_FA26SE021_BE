using System.Text;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationDirectory;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Application.TenantSites;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;

/// <summary>Additional FN-011/012/013 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class TenantLifecycleTests
{
    // FN-011-01
    private static Task<PagedResponse<AssociationDirectoryItemResponse>> Search(string? search, int page = 1, int size = 20)
        => new AssociationDirectoryQueryHandler(Directory()).Handle(new AssociationDirectoryQuery(search, page, size), default);

    [Fact, UnitCase("FN-011-01", "UTCID05", "B", Pre = "Directory query", Input = "page=0",
        Return = "No data", Exception = "ApplicationValidationException")]
    public async Task FN011_01_UTCID05_Directory_PageZero_Rejected()
        => await Assert.ThrowsAsync<ApplicationValidationException>(() => new PlatformListQueries(null!).GetAssociationDirectoryAsync(null, 0, 20, default));

    [Fact, UnitCase("FN-011-01", "UTCID06", "B", Pre = "Directory query", Input = "pageSize=0",
        Return = "No data", Exception = "ApplicationValidationException")]
    public async Task FN011_01_UTCID06_Directory_PageSizeZero_Rejected()
        => await Assert.ThrowsAsync<ApplicationValidationException>(() => new PlatformListQueries(null!).GetAssociationDirectoryAsync(null, 1, 0, default));

    [Fact, UnitCase("FN-011-01", "UTCID07", "N", Pre = "2 ACTIVE associations", Input = "search='hhdn hn' (short name)",
        Return = "Only HHDN HN")]
    public async Task FN011_01_UTCID07_Directory_SearchByShortName()
        => Assert.Equal("HHDN HN", Assert.Single((await Search("hhdn hn")).Items).ShortName);

    [Fact, UnitCase("FN-011-01", "UTCID08", "A", Pre = "2 ACTIVE associations", Input = "search='Cần Thơ' (no match)",
        Return = "Empty page; TotalCount=0")]
    public async Task FN011_01_UTCID08_Directory_NoMatch_Empty()
    {
        var page = await Search("Cần Thơ");
        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact, UnitCase("FN-011-01", "UTCID09", "B", Pre = "2 ACTIVE associations", Input = "search='   ' (spaces only)",
        Return = "All 2 ACTIVE associations")]
    public async Task FN011_01_UTCID09_Directory_BlankSearch_ListsAll()
        => Assert.Equal(2, (await Search("   ")).TotalCount);

    [Fact, UnitCase("FN-011-01", "UTCID10", "B", Pre = "2 ACTIVE associations", Input = "page=2; pageSize=1",
        Return = "1 item; TotalCount=2")]
    public async Task FN011_01_UTCID10_Directory_SecondPage()
    {
        var page = await Search(null, 2, 1);
        Assert.Single(page.Items);
        Assert.Equal(2, page.TotalCount);
    }

    [Fact, UnitCase("FN-011-01", "UTCID11", "A", Pre = "Hải Phòng association still PENDING", Input = "search='hải phòng'",
        Return = "Empty (non-ACTIVE never listed)")]
    public async Task FN011_01_UTCID11_Directory_PendingNotSearchable()
        => Assert.Empty((await Search("hải phòng")).Items);

    [Fact, UnitCase("FN-011-01", "UTCID12", "N", Pre = "2 ACTIVE associations", Input = "search=' đà nẵng ' (surrounding spaces)",
        Return = "Only HHDN DN (search trimmed)")]
    public async Task FN011_01_UTCID12_Directory_SearchTrimmed()
        => Assert.Equal("HHDN DN", Assert.Single((await Search(" đà nẵng ")).Items).ShortName);

    [Fact, UnitCase("FN-011-01", "UTCID13", "N", Pre = "ACTIVE Đà Nẵng and Hà Nội associations", Input = "search=null",
        Return = "Ordered by display name (Đà Nẵng before Hà Nội)")]
    public async Task FN011_01_UTCID13_Directory_OrderedByName()
    {
        var names = (await Search(null)).Items.Select(i => i.DisplayName).ToList();
        Assert.Equal(names.OrderBy(n => n).ToList(), names);
    }

    // FN-012-01
    [Fact, UnitCase("FN-012-01", "UTCID05", "B", Pre = "Legal name max 255 chars", Input = "legalName of 256 characters",
        Return = "No tenant", Exception = "DomainValidationException")]
    public void FN012_01_UTCID05_CreatePending_LegalNameTooLong_Rejected()
        => Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(Guid.NewGuid(), "HH_LONG", new string('L', 256), Actor, T0));

    // FN-012-03
    [Fact, UnitCase("FN-012-03", "UTCID05", "B", Pre = "Tenant already PROVISIONING", Input = "StartProvisioning() again",
        Return = "false; version unchanged")]
    public void FN012_03_UTCID05_StartProvisioningTwice_Idempotent()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HH_A", "Hiep hoi A", Actor, T0);
        tenant.StartProvisioning(T0);
        var version = tenant.Version;
        Assert.False(tenant.StartProvisioning(T0.AddMinutes(1)));
        Assert.Equal(version, tenant.Version);
    }

    [Fact, UnitCase("FN-012-03", "UTCID06", "A", Pre = "Tenant ACTIVE", Input = "StartProvisioning()",
        Return = "Status ACTIVE", Exception = "DomainValidationException")]
    public void FN012_03_UTCID06_StartProvisioningFromActive_Rejected()
        => Assert.Throws<DomainValidationException>(() => Seed.ActiveTenant().StartProvisioning(T0));

    [Fact, UnitCase("FN-012-03", "UTCID07", "N", Pre = "Tenant PROVISIONING", Input = "Activate(T0+1h)",
        Return = "ProvisionedAt = ActivatedAt = T0+1h")]
    public void FN012_03_UTCID07_Activate_SetsTimestamps()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HH_B", "Hiep hoi B", Actor, T0);
        tenant.StartProvisioning(T0);
        Assert.True(tenant.Activate(T0.AddHours(1)));
        Assert.Equal(T0.AddHours(1), tenant.ProvisionedAt);
        Assert.Equal(T0.AddHours(1), tenant.ActivatedAt);
    }

    [Fact, UnitCase("FN-012-03", "UTCID08", "N", Pre = "Tenant PENDING", Input = "StartProvisioning then Activate",
        Return = "History: created, PENDING->PROVISIONING, PROVISIONING->ACTIVE; version 3")]
    public void FN012_03_UTCID08_Activation_RecordsHistory()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HH_C", "Hiep hoi C", Actor, T0);
        tenant.StartProvisioning(T0);
        tenant.Activate(T0);
        Assert.Equal(3, tenant.StatusHistory.Count);
        Assert.Equal(3, tenant.Version);
    }

    [Fact, UnitCase("FN-012-03", "UTCID09", "B", Pre = "Tenant already ACTIVE; paid subscription", Input = "complete provisioning again",
        Return = "WasAlreadyActive=true; status ACTIVE")]
    public async Task FN012_03_UTCID09_CompleteTwice_ReportsAlreadyActive()
    {
        var (tenant, sub) = Provisioning();
        var service = new TenantProvisioningService(new Activation(tenant, sub), new Storage(), new FixedClock());
        await service.CompleteAsync(tenant.TenantId, default);
        Assert.True((await service.CompleteAsync(tenant.TenantId, default)).WasAlreadyActive);
    }

    [Fact, UnitCase("FN-012-03", "UTCID10", "N", Pre = "Tenant PROVISIONING; storage ready", Input = "complete provisioning",
        Return = "Storage checked first, then activation persisted")]
    public async Task FN012_03_UTCID10_Complete_ChecksStorageFirst()
    {
        var (tenant, sub) = Provisioning();
        var storage = new Storage();
        var activation = new Activation(tenant, sub);
        await new TenantProvisioningService(activation, storage, new FixedClock()).CompleteAsync(tenant.TenantId, default);
        Assert.True(storage.Called && activation.Called);
    }

    [Fact, UnitCase("FN-012-03", "UTCID11", "N", Pre = "Tenant PROVISIONING; yearly subscription ACTIVE", Input = "complete provisioning",
        Return = "Result carries subscription ACTIVE and a 1-year term")]
    public async Task FN012_03_UTCID11_Complete_ReturnsSubscriptionTerm()
    {
        var (tenant, sub) = Provisioning();
        var result = await new TenantProvisioningService(new Activation(tenant, sub), new Storage(), new FixedClock()).CompleteAsync(tenant.TenantId, default);
        Assert.Equal("ACTIVE", result.SubscriptionStatus);
        Assert.Equal(T0.AddYears(1), result.EndsAt);
    }

    [Fact, UnitCase("FN-012-03", "UTCID12", "B", Pre = "Payment for invoice INV1 already confirmed", Input = "ConfirmVerifiedPayment(INV1) again",
        Return = "false (acknowledgement only)")]
    public void FN012_03_UTCID12_ConfirmSameInvoiceTwice_Idempotent()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        var invoice = Guid.NewGuid();
        sub.ConfirmVerifiedPayment(invoice, T0);
        Assert.False(sub.ConfirmVerifiedPayment(invoice, T0.AddMinutes(1)));
    }

    [Fact, UnitCase("FN-012-03", "UTCID13", "A", Pre = "Payment for invoice INV1 already confirmed", Input = "ConfirmVerifiedPayment(INV2)",
        Return = "Still bound to INV1", Exception = "DomainValidationException")]
    public void FN012_03_UTCID13_ConfirmDifferentInvoice_Rejected()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        var invoice = Guid.NewGuid();
        sub.ConfirmVerifiedPayment(invoice, T0);
        Assert.Throws<DomainValidationException>(() => sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0));
        Assert.Equal(invoice, sub.BillingInvoiceId);
    }

    [Fact, UnitCase("FN-012-03", "UTCID14", "A", Pre = "Subscription PENDING_PAYMENT", Input = "ConfirmVerifiedPayment(Guid.Empty)",
        Return = "No invoice bound", Exception = "DomainValidationException")]
    public void FN012_03_UTCID14_ConfirmEmptyInvoice_Rejected()
        => Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0)
            .ConfirmVerifiedPayment(Guid.Empty, T0));

    [Fact, UnitCase("FN-012-03", "UTCID15", "A", Pre = "Subscription PENDING_PAYMENT without verified invoice", Input = "Activate()",
        Return = "Status PENDING_PAYMENT", Exception = "DomainValidationException")]
    public void FN012_03_UTCID15_ActivateUnpaidSubscription_Rejected()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        Assert.Throws<DomainValidationException>(() => sub.Activate(T0, BillingPeriod.MONTHLY));
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, sub.Status);
    }

    [Fact, UnitCase("FN-012-03", "UTCID16", "B", Pre = "Subscription already ACTIVE", Input = "Activate() again",
        Return = "false; term unchanged")]
    public void FN012_03_UTCID16_ActivateSubscriptionTwice_Idempotent()
    {
        var (_, sub) = Provisioning();
        var ends = sub.EndsAt;
        Assert.False(sub.Activate(T0.AddDays(1), BillingPeriod.YEARLY));
        Assert.Equal(ends, sub.EndsAt);
    }

    [Fact, UnitCase("FN-012-03", "UTCID17", "N", Pre = "Paid MONTHLY subscription", Input = "Activate(T0+2d, MONTHLY)",
        Return = "ACTIVE; StartsAt=T0+2d; EndsAt one month later")]
    public void FN012_03_UTCID17_ActivateMonthly_RecalculatesTerm()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        Assert.True(sub.Activate(T0.AddDays(2), BillingPeriod.MONTHLY));
        Assert.Equal(T0.AddDays(2), sub.StartsAt);
        Assert.Equal(TenantSubscription.CalculateEndsAt(T0.AddDays(2), BillingPeriod.MONTHLY), sub.EndsAt);
    }

    [Fact, UnitCase("FN-012-03", "UTCID18", "B", Pre = "Leap day start 29/02/2028", Input = "YEARLY term",
        Return = "Ends 28/02/2029")]
    public void FN012_03_UTCID18_YearlyTerm_FromLeapDay()
    {
        var leap = new DateTimeOffset(2028, 2, 29, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2029, 2, 28, 0, 0, 0, TimeSpan.Zero), TenantSubscription.CalculateEndsAt(leap, BillingPeriod.YEARLY));
    }

    [Fact, UnitCase("FN-012-03", "UTCID19", "A", Pre = "Tenant ACTIVE subscription not yet paid", Input = "Activate() on the tenant while PENDING",
        Return = "Tenant stays PENDING; only the creation history entry", Exception = "DomainValidationException")]
    public void FN012_03_UTCID19_ActivatePendingTenant_HistoryUnchanged()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HH_D", "Hiep hoi D", Actor, T0);
        Assert.Throws<DomainValidationException>(() => tenant.Activate(T0));
        Assert.Single(tenant.StatusHistory);
    }

    // FN-012-04
    private static readonly byte[] Png = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82];
    private static readonly byte[] Jpeg = [255, 216, 255, 224, 0, 16, 74, 70, 73, 70, 0, 1, 1, 0];
    private static Task<AssociationLegalView> Upload(string type, string name, string media, byte[] content, TestAccount? account = null)
        => new AssociationVerificationService(null!, account ?? new TestAccount(), new AllowAllAccess(), new FixedClock(), null!, new DocumentCatalog())
            .UploadAsync(Guid.NewGuid(), null, type, name, media, content, default);
    private static async Task<string> Invalid(Func<Task> action) => (await Assert.ThrowsAsync<ApplicationValidationException>(action)).Code;

    [Fact, UnitCase("FN-012-04", "UTCID06", "B", Pre = "Minimum file size 12 bytes", Input = "PDF header in an 11-byte file",
        Return = "Nothing stored", Exception = "ApplicationValidationException LEGAL_DOCUMENT_INVALID")]
    public async Task FN012_04_UTCID06_Upload_TooSmall_Rejected()
        => Assert.Equal("LEGAL_DOCUMENT_INVALID", await Invalid(() => Upload("ESTABLISHMENT", "a.pdf", "application/pdf", Encoding.ASCII.GetBytes("%PDF-1.7 ab"))));

    [Fact, UnitCase("FN-012-04", "UTCID07", "B", Pre = "Max file size 5 MB", Input = "valid PDF of exactly 5 MB with type NOT_LISTED",
        Return = "Size accepted; refused only for the type", Exception = "ConflictException DOCUMENT_TYPE_NOT_ACTIVE")]
    public async Task FN012_04_UTCID07_Upload_ExactlyMaxSize_PassesSizeCheck()
    {
        var content = new byte[AssociationVerificationService.MaximumFileBytes];
        Encoding.ASCII.GetBytes("%PDF-").CopyTo(content, 0);
        Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", (await Assert.ThrowsAsync<ConflictException>(() => Upload("NOT_LISTED", "a.pdf", "application/pdf", content))).Code);
    }

    [Fact, UnitCase("FN-012-04", "UTCID08", "A", Pre = "Association uploads a document", Input = "fileName='   '",
        Return = "Nothing stored", Exception = "ApplicationValidationException LEGAL_DOCUMENT_INVALID")]
    public async Task FN012_04_UTCID08_Upload_BlankName_Rejected()
        => Assert.Equal("LEGAL_DOCUMENT_INVALID", await Invalid(() => Upload("ESTABLISHMENT", "   ", "application/pdf", Pdf)));

    [Fact, UnitCase("FN-012-04", "UTCID09", "B", Pre = "File name max 200 chars", Input = "fileName of 201 characters",
        Return = "Nothing stored", Exception = "ApplicationValidationException LEGAL_DOCUMENT_INVALID")]
    public async Task FN012_04_UTCID09_Upload_NameTooLong_Rejected()
        => Assert.Equal("LEGAL_DOCUMENT_INVALID", await Invalid(() => Upload("ESTABLISHMENT", new string('n', 197) + ".pdf", "application/pdf", Pdf)));

    [Fact, UnitCase("FN-012-04", "UTCID10", "A", Pre = "Association uploads a document", Input = "fileName containing a line break",
        Return = "Nothing stored", Exception = "ApplicationValidationException LEGAL_DOCUMENT_INVALID")]
    public async Task FN012_04_UTCID10_Upload_ControlCharacterName_Rejected()
        => Assert.Equal("LEGAL_DOCUMENT_INVALID", await Invalid(() => Upload("ESTABLISHMENT", "quyet\ndinh.pdf", "application/pdf", Pdf)));

    [Fact, UnitCase("FN-012-04", "UTCID11", "A", Pre = "Association uploads a document", Input = "mediaType=text/plain",
        Return = "Nothing stored", Exception = "ApplicationValidationException LEGAL_DOCUMENT_INVALID")]
    public async Task FN012_04_UTCID11_Upload_UnsupportedType_Rejected()
        => Assert.Equal("LEGAL_DOCUMENT_INVALID", await Invalid(() => Upload("ESTABLISHMENT", "a.txt", "text/plain", Pdf)));

    [Fact, UnitCase("FN-012-04", "UTCID12", "N", Pre = "Valid PNG scan", Input = "image/png with PNG signature; type NOT_LISTED",
        Return = "File accepted by validation; refused only for the type", Exception = "ConflictException DOCUMENT_TYPE_NOT_ACTIVE")]
    public async Task FN012_04_UTCID12_Upload_PngAccepted()
        => Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", (await Assert.ThrowsAsync<ConflictException>(() => Upload("NOT_LISTED", "scan.png", "image/png", Png))).Code);

    [Fact, UnitCase("FN-012-04", "UTCID13", "N", Pre = "Valid JPEG scan", Input = "image/jpeg with JPEG signature; type NOT_LISTED",
        Return = "File accepted by validation; refused only for the type", Exception = "ConflictException DOCUMENT_TYPE_NOT_ACTIVE")]
    public async Task FN012_04_UTCID13_Upload_JpegAccepted()
        => Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", (await Assert.ThrowsAsync<ConflictException>(() => Upload("NOT_LISTED", "scan.jpg", "image/jpeg", Jpeg))).Code);

    [Fact, UnitCase("FN-012-04", "UTCID14", "A", Pre = "Association uploads a document", Input = "declared image/png but content is a PDF",
        Return = "Nothing stored", Exception = "ApplicationValidationException LEGAL_DOCUMENT_INVALID")]
    public async Task FN012_04_UTCID14_Upload_MismatchedSignature_Rejected()
        => Assert.Equal("LEGAL_DOCUMENT_INVALID", await Invalid(() => Upload("ESTABLISHMENT", "scan.png", "image/png", Pdf)));

    [Fact, UnitCase("FN-012-04", "UTCID15", "N", Pre = "Association operator with dossier permissions", Input = "Association(tenant, write=true)",
        Return = "Allowed (no exception)")]
    public void FN012_04_UTCID15_AssociationOperator_Allowed()
        => Assert.Null(Record.Exception(() => Legal().Association(Guid.NewGuid(), write: true)));

    [Fact, UnitCase("FN-012-04", "UTCID16", "A", Pre = "Association member without TENANT_PROFILE_UPDATE", Input = "Association(tenant, write=true)",
        Return = "Refused", Exception = "ForbiddenException")]
    public void FN012_04_UTCID16_WithoutWritePermission_Forbidden()
    {
        var tenant = Guid.NewGuid();
        var account = TestAccount.Association(tenant, TenantPermissions.ProfileRead);
        var service = new AssociationVerificationService(null!, account, new TenantAccessAuthorizer(account), new FixedClock(), null!, new DocumentCatalog());
        Assert.Throws<ForbiddenException>(() => service.Association(tenant, write: true));
    }

    [Fact, UnitCase("FN-012-04", "UTCID17", "A", Pre = "Caller not signed in", Input = "open onboarding dossier",
        Return = "Refused", Exception = "ForbiddenException")]
    public async Task FN012_04_UTCID17_Onboarding_Unauthenticated_Forbidden()
        => await Assert.ThrowsAsync<ForbiddenException>(() => new AssociationVerificationService(null!, new TestAccount { IsAuthenticated = false },
            new AllowAllAccess(), new FixedClock(), null!, new DocumentCatalog()).OnboardingTenantAsync(Guid.NewGuid(), default));

    [Fact, UnitCase("FN-012-04", "UTCID18", "A", Pre = "Authenticated principal without account id", Input = "open onboarding dossier",
        Return = "Refused", Exception = "ForbiddenException")]
    public async Task FN012_04_UTCID18_Onboarding_NoAccountId_Forbidden()
        => await Assert.ThrowsAsync<ForbiddenException>(() => new AssociationVerificationService(null!, new TestAccount { AccountId = null },
            new AllowAllAccess(), new FixedClock(), null!, new DocumentCatalog()).OnboardingTenantAsync(Guid.NewGuid(), default));

    // FN-012-05
    [Fact, UnitCase("FN-012-05", "UTCID05", "A", Pre = "Caller not signed in", Input = "approve dossier",
        Return = "No decision", Exception = "ForbiddenException")]
    public async Task FN012_05_UTCID05_Approve_Unauthenticated_Forbidden()
        => await Assert.ThrowsAsync<ForbiddenException>(() => new AssociationVerificationService(null!, new TestAccount { IsAuthenticated = false },
            new AllowAllAccess(), new FixedClock(), null!, new DocumentCatalog()).ApproveAsync(Guid.NewGuid(), new AssociationVerificationDecision { Version = 1 }, default));

    [Fact, UnitCase("FN-012-05", "UTCID06", "A", Pre = "Association admin holding every profile permission", Input = "approve own dossier",
        Return = "No decision (only Super Admin reviews)", Exception = "ForbiddenException")]
    public async Task FN012_05_UTCID06_Approve_AssociationAdmin_Forbidden()
    {
        var tenant = Guid.NewGuid();
        var account = TestAccount.Association(tenant, TenantPermissions.ProfileRead, TenantPermissions.ProfileUpdate);
        await Assert.ThrowsAsync<ForbiddenException>(() => new AssociationVerificationService(null!, account, new AllowAllAccess(), new FixedClock(), null!, new DocumentCatalog())
            .ApproveAsync(Guid.NewGuid(), new AssociationVerificationDecision { Version = 1, Reason = "Tu duyet" }, default));
    }

    [Fact, UnitCase("FN-012-05", "UTCID07", "A", Pre = "Association operator", Input = "open review queue",
        Return = "No list", Exception = "ForbiddenException")]
    public async Task FN012_05_UTCID07_Queue_NotSuperAdmin_Forbidden()
        => await Assert.ThrowsAsync<ForbiddenException>(() => Legal().QueueAsync(null, default));

    [Fact, UnitCase("FN-012-05", "UTCID08", "B", Pre = "Status names are case-sensitive", Input = "status='submitted'",
        Return = "No list", Exception = "ApplicationValidationException INVALID_STATUS")]
    public async Task FN012_05_UTCID08_Queue_LowerCaseStatus_Rejected()
        => Assert.Equal("INVALID_STATUS", await Invalid(() => Legal(superAdmin: true).QueueAsync("submitted", default)));

    [Fact, UnitCase("FN-012-05", "UTCID09", "A", Pre = "SA opens review queue", Input = "status='1' (numeric)",
        Return = "No list", Exception = "ApplicationValidationException INVALID_STATUS")]
    public async Task FN012_05_UTCID09_Queue_NumericStatus_Rejected()
        => Assert.Equal("INVALID_STATUS", await Invalid(() => Legal(superAdmin: true).QueueAsync("1", default)));

    [Fact, UnitCase("FN-012-05", "UTCID10", "B", Pre = "SA opens review queue", Input = "status='' (empty)",
        Return = "No list", Exception = "ApplicationValidationException INVALID_STATUS")]
    public async Task FN012_05_UTCID10_Queue_EmptyStatus_Rejected()
        => Assert.Equal("INVALID_STATUS", await Invalid(() => Legal(superAdmin: true).QueueAsync("", default)));

    [Fact, UnitCase("FN-012-05", "UTCID11", "N", Pre = "Dossier REJECTED", Input = "state flags",
        Return = "Closed and read-only")]
    public void FN012_05_UTCID11_RejectedState()
    {
        var rejected = new AssociationVerification { Status = AssociationVerificationStatus.REJECTED, DueAt = T0.AddDays(-1) };
        Assert.False(rejected.IsOpen || rejected.IsEditable || rejected.IsOverdue(T0));
    }

    [Fact, UnitCase("FN-012-05", "UTCID12", "N", Pre = "Reverification CANCELLED", Input = "state flags",
        Return = "Closed and read-only")]
    public void FN012_05_UTCID12_CancelledState()
    {
        var cancelled = new AssociationVerification { Status = AssociationVerificationStatus.CANCELLED };
        Assert.False(cancelled.IsOpen || cancelled.IsEditable);
    }

    [Fact, UnitCase("FN-012-05", "UTCID13", "B", Pre = "Dossier SUBMITTED, deadline passed yesterday", Input = "IsOverdue(T0)",
        Return = "false (waiting for SA, not for the association)")]
    public void FN012_05_UTCID13_SubmittedPastDue_NotOverdue()
        => Assert.False(new AssociationVerification { Status = AssociationVerificationStatus.SUBMITTED, DueAt = T0.AddDays(-1) }.IsOverdue(T0));

    [Fact, UnitCase("FN-012-05", "UTCID14", "B", Pre = "NEED_MORE_INFO due 1 second after T0", Input = "IsOverdue(T0)",
        Return = "false")]
    public void FN012_05_UTCID14_NeedMoreInfoBeforeDeadline_NotOverdue()
        => Assert.False(new AssociationVerification { Status = AssociationVerificationStatus.NEED_MORE_INFO, DueAt = T0.AddSeconds(1) }.IsOverdue(T0));

    [Fact, UnitCase("FN-012-05", "UTCID15", "N", Pre = "DRAFT dossier without deadline", Input = "IsOverdue(T0+1 year)",
        Return = "false")]
    public void FN012_05_UTCID15_DraftWithoutDeadline_NeverOverdue()
        => Assert.False(new AssociationVerification { Status = AssociationVerificationStatus.DRAFT }.IsOverdue(T0.AddYears(1)));

    [Fact, UnitCase("FN-012-05", "UTCID16", "A", Pre = "Association ACTIVE (not suspended)", Input = "Restore() after approval",
        Return = "Status ACTIVE", Exception = "DomainValidationException")]
    public void FN012_05_UTCID16_RestoreActive_Rejected()
        => Assert.Throws<DomainValidationException>(() => Seed.ActiveTenant().Restore(Actor, "Hồ sơ pháp lý bổ sung đã được duyệt.", T0));

    [Fact, UnitCase("FN-012-05", "UTCID17", "A", Pre = "Association SUSPENDED", Input = "Restore(reason='  ')",
        Return = "Status SUSPENDED", Exception = "DomainValidationException")]
    public void FN012_05_UTCID17_RestoreBlankReason_Rejected()
    {
        var tenant = Seed.ActiveTenant();
        tenant.Suspend(Actor, "Quá hạn bổ sung hồ sơ", T0);
        Assert.Throws<DomainValidationException>(() => tenant.Restore(Actor, "  ", T0));
        Assert.Equal(TenantStatus.SUSPENDED, tenant.Status);
    }

    [Fact, UnitCase("FN-012-05", "UTCID18", "N", Pre = "Association ACTIVE", Input = "Suspend for overdue dossier, then Restore on approval",
        Return = "Version +2; 2 history entries")]
    public void FN012_05_UTCID18_SuspendRestore_History()
    {
        var tenant = Seed.ActiveTenant();
        var version = tenant.Version;
        var history = tenant.StatusHistory.Count;
        tenant.Suspend(Actor, "Quá hạn bổ sung hồ sơ", T0);
        tenant.Restore(Actor, "Đã duyệt hồ sơ", T0.AddDays(1));
        Assert.Equal(version + 2, tenant.Version);
        Assert.Equal(history + 2, tenant.StatusHistory.Count);
    }

    [Fact, UnitCase("FN-012-05", "UTCID19", "N", Pre = "Dossier DRAFT due tomorrow", Input = "state flags at T0",
        Return = "Open and editable; not overdue")]
    public void FN012_05_UTCID19_DraftState()
    {
        var draft = new AssociationVerification { Status = AssociationVerificationStatus.DRAFT, DueAt = T0.AddDays(1) };
        Assert.True(draft.IsOpen && draft.IsEditable);
        Assert.False(draft.IsOverdue(T0));
    }

    // FN-013-01
    private static TenantSubdomainView View(string? subdomain = null, string? shortName = "HHDN Hòa Bình", bool manage = true, string code = "HHDN_HB")
        => new(Guid.NewGuid(), code, subdomain, 3, shortName, null, manage);
    private static Task<TenantSubdomainView> Suggest(SiteStore store) => new TenantSiteHandlers(store, new SiteSettings(), new FixedClock()).Handle(new GetTenantSubdomainQuery(Guid.NewGuid()), default);

    [Fact, UnitCase("FN-013-01", "UTCID05", "A", Pre = "Tenant id unknown", Input = "get subdomain view",
        Return = "No data", Exception = "NotFoundException")]
    public async Task FN013_01_UTCID05_Subdomain_UnknownTenant_NotFound()
        => await Assert.ThrowsAsync<NotFoundException>(() => Suggest(new SiteStore()));

    [Fact, UnitCase("FN-013-01", "UTCID06", "N", Pre = "Association already uses subdomain hhdn-hb", Input = "get subdomain view",
        Return = "Current subdomain; no suggestion")]
    public async Task FN013_01_UTCID06_Subdomain_Existing_NoSuggestion()
    {
        var view = await Suggest(new SiteStore { Subdomain = View("hhdn-hb") });
        Assert.Equal("hhdn-hb", view.Subdomain);
        Assert.Null(view.SuggestedSubdomain);
    }

    [Fact, UnitCase("FN-013-01", "UTCID07", "A", Pre = "Association not yet operational", Input = "get subdomain view",
        Return = "No suggestion")]
    public async Task FN013_01_UTCID07_Subdomain_NotOperational_NoSuggestion()
        => Assert.Null((await Suggest(new SiteStore { Subdomain = View(manage: false) })).SuggestedSubdomain);

    [Fact, UnitCase("FN-013-01", "UTCID08", "B", Pre = "Both short-name slug and code slug taken", Input = "get subdomain view",
        Return = "No suggestion")]
    public async Task FN013_01_UTCID08_Subdomain_AllCandidatesTaken()
    {
        var store = new SiteStore { Subdomain = View() };
        store.Taken.Add("hhdn-hoa-binh");
        store.Taken.Add("hhdn-hb");
        Assert.Null((await Suggest(store)).SuggestedSubdomain);
    }

    [Fact, UnitCase("FN-013-01", "UTCID09", "N", Pre = "Association without short name, code HHDN_QN", Input = "get subdomain view",
        Return = "SuggestedSubdomain=hhdn-qn")]
    public async Task FN013_01_UTCID09_Subdomain_NoShortName_UsesCode()
        => Assert.Equal("hhdn-qn", (await Suggest(new SiteStore { Subdomain = View(shortName: null, code: "HHDN_QN") })).SuggestedSubdomain);

    [Fact, UnitCase("FN-013-01", "UTCID10", "A", Pre = "Short name 'Admin' slugs to a reserved label", Input = "get subdomain view",
        Return = "Reserved label skipped; code slug suggested")]
    public async Task FN013_01_UTCID10_Subdomain_ReservedSkipped()
        => Assert.Equal("hhdn-hb", (await Suggest(new SiteStore { Subdomain = View(shortName: "Admin") })).SuggestedSubdomain);

    // FN-013-02
    [Fact, UnitCase("FN-013-02", "UTCID06", "A", Pre = "Association ACTIVE", Input = "Suspend(reason='  ')",
        Return = "Status ACTIVE", Exception = "DomainValidationException")]
    public void FN013_02_UTCID06_Suspend_BlankReason_Rejected()
        => Assert.Throws<DomainValidationException>(() => Seed.ActiveTenant().Suspend(Actor, "  ", T0));

    [Fact, UnitCase("FN-013-02", "UTCID07", "B", Pre = "Reason max 500 chars", Input = "reason of 500 characters",
        Return = "Status SUSPENDED")]
    public void FN013_02_UTCID07_Suspend_ReasonAtLimit()
        => Assert.True(Seed.ActiveTenant().Suspend(Actor, new string('r', 500), T0));

    [Fact, UnitCase("FN-013-02", "UTCID08", "B", Pre = "Reason max 500 chars", Input = "reason of 501 characters",
        Return = "Status ACTIVE", Exception = "DomainValidationException")]
    public void FN013_02_UTCID08_Suspend_ReasonTooLong_Rejected()
        => Assert.Throws<DomainValidationException>(() => Seed.ActiveTenant().Suspend(Actor, new string('r', 501), T0));

    [Fact, UnitCase("FN-013-02", "UTCID09", "A", Pre = "Association ACTIVE", Input = "reason containing a tab-free control character (\\u0007)",
        Return = "Status ACTIVE", Exception = "DomainValidationException")]
    public void FN013_02_UTCID09_Suspend_ControlCharacter_Rejected()
        => Assert.Throws<DomainValidationException>(() => Seed.ActiveTenant().Suspend(Actor, "Vi pham\u0007", T0));

    [Fact, UnitCase("FN-013-02", "UTCID10", "A", Pre = "Association PENDING", Input = "Suspend()",
        Return = "Status PENDING", Exception = "DomainValidationException")]
    public void FN013_02_UTCID10_Suspend_Pending_Rejected()
        => Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(Guid.NewGuid(), "HH_S", "Hiep hoi S", Actor, T0).Suspend(Actor, "Vi pham", T0));

    [Fact, UnitCase("FN-013-02", "UTCID11", "A", Pre = "Association already SUSPENDED", Input = "Suspend() again",
        Return = "Status SUSPENDED", Exception = "DomainValidationException")]
    public void FN013_02_UTCID11_Suspend_AlreadySuspended_Rejected()
    {
        var tenant = Seed.ActiveTenant();
        tenant.Suspend(Actor, "Vi pham", T0);
        Assert.Throws<DomainValidationException>(() => tenant.Suspend(Actor, "Vi pham lan 2", T0));
    }

    [Fact, UnitCase("FN-013-02", "UTCID12", "A", Pre = "Association ACTIVE", Input = "Restore()",
        Return = "Status ACTIVE", Exception = "DomainValidationException")]
    public void FN013_02_UTCID12_Restore_Active_Rejected()
        => Assert.Throws<DomainValidationException>(() => Seed.ActiveTenant().Restore(Actor, "Da khac phuc", T0));

    [Fact, UnitCase("FN-013-02", "UTCID13", "B", Pre = "Association ACTIVE", Input = "Reactivate()",
        Return = "false (already active)")]
    public void FN013_02_UTCID13_Reactivate_Active_NoChange()
        => Assert.False(Seed.ActiveTenant().Reactivate(Actor, T0));

    [Fact, UnitCase("FN-013-02", "UTCID14", "A", Pre = "Association SUSPENDED", Input = "Reactivate()",
        Return = "Status SUSPENDED (use Restore)", Exception = "DomainValidationException")]
    public void FN013_02_UTCID14_Reactivate_Suspended_Rejected()
    {
        var tenant = Seed.ActiveTenant();
        tenant.Suspend(Actor, "Vi pham", T0);
        Assert.Throws<DomainValidationException>(() => tenant.Reactivate(Actor, T0));
    }

    [Fact, UnitCase("FN-013-02", "UTCID15", "A", Pre = "Association ACTIVE", Input = "Suspend with actor Guid.Empty",
        Return = "Status ACTIVE", Exception = "DomainValidationException")]
    public void FN013_02_UTCID15_Suspend_EmptyActor_Rejected()
        => Assert.Throws<DomainValidationException>(() => Seed.ActiveTenant().Suspend(Guid.Empty, "Vi pham", T0));

    [Fact, UnitCase("FN-013-02", "UTCID16", "N", Pre = "Association ACTIVE", Input = "Suspend(reason='Kiem tra')",
        Return = "Version +1; history ACTIVE->SUSPENDED")]
    public void FN013_02_UTCID16_Suspend_RecordsHistory()
    {
        var tenant = Seed.ActiveTenant();
        var version = tenant.Version;
        var history = tenant.StatusHistory.Count;
        tenant.Suspend(Actor, "Kiem tra", T0);
        Assert.Equal(version + 1, tenant.Version);
        Assert.Equal(history + 1, tenant.StatusHistory.Count);
    }

    [Fact, UnitCase("FN-013-02", "UTCID17", "N", Pre = "SA signed in", Input = "suspend via TenantOperationsService",
        Return = "Repository asked to suspend")]
    public async Task FN013_02_UTCID17_Service_Suspend_CallsRepository()
    {
        var repo = new RecordingOperations();
        await new TenantOperationsService(repo, new AllowAllAccess(), TestAccount.SuperAdmin(), new FixedClock())
            .ChangeSuspensionAsync(Guid.NewGuid(), true, new TenantSuspensionRequest { Version = 1, Reason = "Kiem tra" }, default);
        Assert.Equal(["suspend"], repo.Calls);
    }

    [Fact, UnitCase("FN-013-02", "UTCID18", "N", Pre = "SA signed in", Input = "restore via TenantOperationsService",
        Return = "Repository asked to restore")]
    public async Task FN013_02_UTCID18_Service_Restore_CallsRepository()
    {
        var repo = new RecordingOperations();
        await new TenantOperationsService(repo, new AllowAllAccess(), TestAccount.SuperAdmin(), new FixedClock())
            .ChangeSuspensionAsync(Guid.NewGuid(), false, new TenantSuspensionRequest { Version = 2, Reason = "Da khac phuc" }, default);
        Assert.Equal(["restore"], repo.Calls);
    }

    // FN-013-03
    private static Tenant Closing()
    {
        var tenant = Seed.ActiveTenant();
        tenant.StartClosing(Actor, T0);
        return tenant;
    }

    [Fact, UnitCase("FN-013-03", "UTCID05", "B", Pre = "Association already CLOSING", Input = "StartClosing() again",
        Return = "false; version unchanged")]
    public void FN013_03_UTCID05_StartClosingTwice_Idempotent()
    {
        var tenant = Closing();
        var version = tenant.Version;
        Assert.False(tenant.StartClosing(Actor, T0.AddMinutes(1)));
        Assert.Equal(version, tenant.Version);
    }

    [Fact, UnitCase("FN-013-03", "UTCID06", "A", Pre = "Association SUSPENDED", Input = "StartClosing()",
        Return = "Status SUSPENDED", Exception = "DomainValidationException")]
    public void FN013_03_UTCID06_StartClosingSuspended_Rejected()
    {
        var tenant = Seed.ActiveTenant();
        tenant.Suspend(Actor, "Vi pham", T0);
        Assert.Throws<DomainValidationException>(() => tenant.StartClosing(Actor, T0));
    }

    [Fact, UnitCase("FN-013-03", "UTCID07", "A", Pre = "Association PENDING", Input = "StartClosing()",
        Return = "Status PENDING", Exception = "DomainValidationException")]
    public void FN013_03_UTCID07_StartClosingPending_Rejected()
        => Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(Guid.NewGuid(), "HH_E", "Hiep hoi E", Actor, T0).StartClosing(Actor, T0));

    [Fact, UnitCase("FN-013-03", "UTCID08", "B", Pre = "Association already CLOSED", Input = "Close() again",
        Return = "false; ClosedAt unchanged")]
    public void FN013_03_UTCID08_CloseTwice_Idempotent()
    {
        var tenant = Closing();
        tenant.Close(Actor, T0.AddHours(1));
        Assert.False(tenant.Close(Actor, T0.AddHours(2)));
        Assert.Equal(T0.AddHours(1), tenant.ClosedAt);
    }

    [Fact, UnitCase("FN-013-03", "UTCID09", "N", Pre = "Association CLOSING", Input = "Close(T0+1h)",
        Return = "ClosedAt = T0+1h")]
    public void FN013_03_UTCID09_Close_SetsClosedAt()
    {
        var tenant = Closing();
        tenant.Close(Actor, T0.AddHours(1));
        Assert.Equal(T0.AddHours(1), tenant.ClosedAt);
    }

    [Fact, UnitCase("FN-013-03", "UTCID10", "A", Pre = "Association SUSPENDED", Input = "Close()",
        Return = "Status SUSPENDED", Exception = "DomainValidationException")]
    public void FN013_03_UTCID10_CloseSuspended_Rejected()
    {
        var tenant = Seed.ActiveTenant();
        tenant.Suspend(Actor, "Vi pham", T0);
        Assert.Throws<DomainValidationException>(() => tenant.Close(Actor, T0));
    }

    [Fact, UnitCase("FN-013-03", "UTCID11", "A", Pre = "Association ACTIVE", Input = "StartClosing with actor Guid.Empty",
        Return = "Status ACTIVE", Exception = "DomainValidationException")]
    public void FN013_03_UTCID11_StartClosingEmptyActor_Rejected()
        => Assert.Throws<DomainValidationException>(() => Seed.ActiveTenant().StartClosing(Guid.Empty, T0));

    [Fact, UnitCase("FN-013-03", "UTCID12", "N", Pre = "Association ACTIVE", Input = "StartClosing then Close",
        Return = "2 more history entries; version +2")]
    public void FN013_03_UTCID12_CloseFlow_RecordsHistory()
    {
        var tenant = Seed.ActiveTenant();
        var version = tenant.Version;
        var history = tenant.StatusHistory.Count;
        tenant.StartClosing(Actor, T0);
        tenant.Close(Actor, T0);
        Assert.Equal(version + 2, tenant.Version);
        Assert.Equal(history + 2, tenant.StatusHistory.Count);
    }

    [Fact, UnitCase("FN-013-03", "UTCID13", "A", Pre = "Association CLOSING", Input = "Suspend()",
        Return = "Status CLOSING", Exception = "DomainValidationException")]
    public void FN013_03_UTCID13_SuspendClosing_Rejected()
        => Assert.Throws<DomainValidationException>(() => Closing().Suspend(Actor, "Vi pham", T0));

    [Fact, UnitCase("FN-013-03", "UTCID14", "N", Pre = "Association ACTIVE", Input = "StartClosing at 10:00 +07:00",
        Return = "UpdatedAt stored in UTC (03:00Z)")]
    public void FN013_03_UTCID14_StartClosing_StoresUtc()
    {
        var tenant = Seed.ActiveTenant();
        tenant.StartClosing(Actor, new DateTimeOffset(2026, 10, 31, 10, 0, 0, TimeSpan.FromHours(7)));
        Assert.Equal(TimeSpan.Zero, tenant.UpdatedAt.Offset);
        Assert.Equal(T0, tenant.UpdatedAt);
    }

    [Fact, UnitCase("FN-013-03", "UTCID15", "A", Pre = "Association PENDING", Input = "Close()",
        Return = "Status PENDING", Exception = "DomainValidationException")]
    public void FN013_03_UTCID15_ClosePending_Rejected()
        => Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(Guid.NewGuid(), "HH_F", "Hiep hoi F", Actor, T0).Close(Actor, T0));
}
