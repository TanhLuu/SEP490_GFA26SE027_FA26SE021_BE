using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using System.Text;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.PagedLists.Queries.AssociationDirectory;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Infrastructure.External;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests;
/// <summary>FN-011 association directory/portal, FN-012 onboarding and legal dossier, FN-013 association lifecycle.</summary>
public sealed partial class TenantLifecycleTests
{
    private static readonly DateTimeOffset T0 = FixedClock.T0;
    private static readonly Guid Actor = Guid.NewGuid();
    // FN-011-01 Search and view the association directory
    private static DirectoryQueries Directory()
    {
        var q = new DirectoryQueries();
        foreach (var(code, name, shortName)in new[]
        {
            ("HHDN_HN", "Hiệp hội Doanh nghiệp Hà Nội", "HHDN HN"),
            ("HHDN_DN", "Hiệp hội Doanh nghiệp Đà Nẵng", "HHDN DN")
        }

        )
        {
            var t = Seed.ActiveTenant(code: code, name: name);
            q.Rows.Add((t, TenantProfile.CreateInitial(t.TenantId, name, shortName, "lienhe@hh.vn", null, null, T0)));
        }

        var pending = Tenant.CreatePending(Guid.NewGuid(), "HHDN_HP", "Hiệp hội Hải Phòng", Actor, T0);
        q.Rows.Add((pending, TenantProfile.CreateInitial(pending.TenantId, "Hiệp hội Hải Phòng", "HHHP", "a@hh.vn", null, null, T0)));
        return q;
    }

    [Fact, UnitCase("FN-011-01", "UTCID01", "N", Pre = "2 ACTIVE associations and 1 PENDING", Input = "search=null; page=1; pageSize=20", Return = "2 ACTIVE associations ordered by name (PENDING hidden)")]
    public async Task FN011_01_UTCID01_Directory_ListsOnlyActive()
    {
        var page = await new AssociationDirectoryQueryHandler(Directory()).Handle(new AssociationDirectoryQuery(null, 1, 20), default);
        Assert.Equal(2, page.TotalCount);
        Assert.DoesNotContain(page.Items, i => i.DisplayName.Contains("Hải Phòng"));
    }

    [Fact, UnitCase("FN-011-01", "UTCID02", "N", Pre = "2 ACTIVE associations", Input = "search='đà nẵng'", Return = "Only Hiệp hội Doanh nghiệp Đà Nẵng")]
    public async Task FN011_01_UTCID02_Directory_SearchByName()
    {
        var page = await new AssociationDirectoryQueryHandler(Directory()).Handle(new AssociationDirectoryQuery("đà nẵng", 1, 20), default);
        Assert.Equal("HHDN DN", Assert.Single(page.Items).ShortName);
    }

    [Fact, UnitCase("FN-011-01", "UTCID03", "B", Pre = "Directory query", Input = "page=1; pageSize=101 (max 100)", Return = "No data", Exception = "ApplicationValidationException")]
    public async Task FN011_01_UTCID03_Directory_PageSizeOverLimit_Rejected() => await Assert.ThrowsAsync<ApplicationValidationException>(() => new AssociationDirectoryQueryHandler(Directory()).Handle(new AssociationDirectoryQuery(null, 1, 101), default));
    [Fact, UnitCase("FN-011-01", "UTCID04", "B", Pre = "Directory query", Input = "search of 201 characters (max 200)", Return = "No data", Exception = "ApplicationValidationException")]
    public async Task FN011_01_UTCID04_Directory_SearchTooLong_Rejected() => await Assert.ThrowsAsync<ApplicationValidationException>(() => new AssociationDirectoryQueryHandler(Directory()).Handle(new AssociationDirectoryQuery(new string ('a', 201), 1, 20), default));
    // FN-011-02 View the association public page
    private static (TenantSiteHandlers Handlers, SiteStore Store) Site()
    {
        var store = new SiteStore();
        store.Active["hhdn-hn"] = new TenantSiteView(Guid.NewGuid(), "hhdn-hn", "HHDN Hà Nội", "HHDN", "#1A56DB", null, LogoUrl: "/api/public/tenant-sites/hhdn-hn/logo");
        return (new TenantSiteHandlers(store, new SiteSettings(), new FixedClock()), store);
    }

    [Fact, UnitCase("FN-011-02", "UTCID01", "N", Pre = "ACTIVE association with subdomain hhdn-hn and logo", Input = "subdomain=HHDN-HN", Return = "Public site (lower-cased label) with logo URL and default landing sections")]
    public async Task FN011_02_UTCID01_PublicSite_Found()
    {
        var site = await Site().Handlers.Handle(new GetTenantSiteQuery("HHDN-HN"), default);
        Assert.Equal("HHDN Hà Nội", site.DisplayName);
        Assert.NotNull(site.LogoUrl);
        Assert.True(site.Landing!.IsDefault);
    }

    [Fact, UnitCase("FN-011-02", "UTCID02", "A", Pre = "No association uses 'khong-ton-tai'", Input = "subdomain=khong-ton-tai", Return = "No data", Exception = "NotFoundException")]
    public async Task FN011_02_UTCID02_PublicSite_Unknown_NotFound() => await Assert.ThrowsAsync<NotFoundException>(() => Site().Handlers.Handle(new GetTenantSiteQuery("khong-ton-tai"), default));
    [Fact, UnitCase("FN-011-02", "UTCID03", "A", Pre = "'admin' is a reserved label", Input = "subdomain=admin", Return = "Same not-found answer (no enumeration)", Exception = "NotFoundException")]
    public async Task FN011_02_UTCID03_PublicSite_Reserved_NotFound() => await Assert.ThrowsAsync<NotFoundException>(() => Site().Handlers.Handle(new GetTenantSiteQuery("admin"), default));
    [Fact, UnitCase("FN-011-02", "UTCID04", "B", Pre = "Subdomain rules 3–63 chars", Input = "subdomain='ab' (2 chars)", Return = "Rejected", Exception = "ApplicationValidationException")]
    public void FN011_02_UTCID04_Subdomain_TooShort_Rejected() => Assert.Throws<ApplicationValidationException>(() => TenantSiteRules.Normalize("ab", new SiteSettings().ReservedSubdomains));
    [Fact, UnitCase("FN-011-02", "UTCID05", "N", Pre = "Short name 'HHDN Hòa Bình'", Input = "Slug(short name)", Return = "hhdn-hoa-binh")]
    public void FN011_02_UTCID05_Slug_FromVietnameseName() => Assert.Equal("hhdn-hoa-binh", TenantSiteRules.Slug("HHDN Hòa Bình"));
    // FN-012-01 Create association and appoint AA
    [Fact, UnitCase("FN-012-01", "UTCID01", "N", Pre = "SA creates a managed association", Input = "code=HHDN_DN; legalName=Hiep hoi doanh nghiep Da Nang", Return = "Tenant PENDING, version 1")]
    public void FN012_01_UTCID01_CreatePending_Valid()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HHDN_DN", "Hiep hoi doanh nghiep Da Nang", Actor, T0);
        Assert.Equal(TenantStatus.PENDING, tenant.Status);
        Assert.Equal(1, tenant.Version);
    }

    [Fact, UnitCase("FN-012-01", "UTCID02", "A", Pre = "SA creates a managed association", Input = "code='  ' (blank)", Return = "No tenant", Exception = "DomainValidationException")]
    public void FN012_01_UTCID02_CreatePending_BlankCode_Rejected() => Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(Guid.NewGuid(), "  ", "Hiep hoi", Actor, T0));
    [Fact, UnitCase("FN-012-01", "UTCID03", "B", Pre = "Tenant code max 50 chars", Input = "code of 50 chars, then 51 chars", Return = "50 accepted; 51 rejected", Exception = "DomainValidationException (51 chars)")]
    public void FN012_01_UTCID03_CreatePending_CodeLengthBoundary()
    {
        Assert.Equal(50, Tenant.CreatePending(Guid.NewGuid(), new string ('C', 50), "Hiep hoi", Actor, T0).TenantCode.Length);
        Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(Guid.NewGuid(), new string ('C', 51), "Hiep hoi", Actor, T0));
    }

    [Fact, UnitCase("FN-012-01", "UTCID04", "A", Pre = "Initial profile of the new association", Input = "contactEmail=invalid-email", Return = "No profile", Exception = "DomainValidationException")]
    public void FN012_01_UTCID04_InitialProfile_InvalidEmail_Rejected() => Assert.Throws<DomainValidationException>(() => TenantProfile.CreateInitial(Guid.NewGuid(), "HH", "HH", "invalid-email", null, null, T0));
    // FN-012-02 Choose the initial plan
    [Fact, UnitCase("FN-012-02", "UTCID01", "N", Pre = "Dossier approved; plan version V1 MONTHLY", Input = "CreateInitial(V1, MONTHLY, start=T0)", Return = "Subscription PENDING_PAYMENT, no invoice yet")]
    public void FN012_02_UTCID01_InitialSubscription_PendingPayment()
    {
        var sub = TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), BillingPeriod.MONTHLY, T0);
        Assert.Equal(TenantSubscriptionStatus.PENDING_PAYMENT, sub.Status);
        Assert.Null(sub.BillingInvoiceId);
    }

    [Fact, UnitCase("FN-012-02", "UTCID02", "A", Pre = "No plan chosen", Input = "planVersionId=Guid.Empty", Return = "No subscription", Exception = "DomainValidationException")]
    public void FN012_02_UTCID02_InitialSubscription_EmptyPlan_Rejected() => Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.Empty, BillingPeriod.MONTHLY, T0));
    [Fact, UnitCase("FN-012-02", "UTCID03", "B", Pre = "Start 31/01/2026", Input = "MONTHLY term", Return = "Ends at 28/02/2026 (end of shorter month)")]
    public void FN012_02_UTCID03_MonthlyTerm_EndOfMonth()
    {
        var jan31 = new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2026, 2, 28, 0, 0, 0, TimeSpan.Zero), TenantSubscription.CalculateEndsAt(jan31, BillingPeriod.MONTHLY));
    }

    [Fact, UnitCase("FN-012-02", "UTCID04", "A", Pre = "Unsupported billing period", Input = "billingPeriod=(BillingPeriod)99", Return = "No subscription", Exception = "DomainValidationException")]
    public void FN012_02_UTCID04_UnsupportedPeriod_Rejected() => Assert.Throws<DomainValidationException>(() => TenantSubscription.CreateInitial(Guid.NewGuid(), Guid.NewGuid(), (BillingPeriod)99, T0));
    // FN-012-03 Track and complete activation
    private sealed class Storage(bool fail = false) : ITenantStorageProvisioner
    {
        public bool Called { get; private set; }

        public Task EnsureReadyAsync(Guid tenantId, CancellationToken cancellationToken)
        {
            Called = true;
            return fail ? throw new ServiceUnavailableException("schema provisioning failed") : Task.CompletedTask;
        }

        public Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenantId, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class Activation(Tenant tenant, TenantSubscription subscription) : ITenantActivationStore, IActivationSessionStore
    {
        public bool Called { get; private set; }

        public Task<InboxMessage?> InboxAsync(Guid id, bool tracking, CancellationToken ct) => Task.FromResult<InboxMessage?>(null);
        public Task<Tenant?> TenantAsync(Guid id, bool locked, CancellationToken ct)
        {
            Called = true;
            typeof(Tenant).GetProperty(nameof(Tenant.Profile))!.SetValue(tenant, Seed.Profile(tenant.TenantId));
            if (!tenant.Subscriptions.Contains(subscription))
                ((ICollection<TenantSubscription>)tenant.Subscriptions).Add(subscription);
            var plan = BizConnect.PlatformTenant.Domain.Entities.PlatformPlan.Create("FIXTURE", "Fixture", null, CatalogStatus.ACTIVE, T0);
            var version = PlanVersion.Create(plan.PlanId, 1, 1_000_000m, BillingPeriod.YEARLY, T0, null, T0, [], []);
            typeof(TenantSubscription).GetProperty(nameof(TenantSubscription.PlanVersion))!.SetValue(subscription, version);
            return Task.FromResult<Tenant?>(tenant);
        }

        public Task<Guid?> SubscriptionOwnerAsync(Guid id, CancellationToken ct) => Task.FromResult<Guid?>(tenant.TenantId);
        public Task<bool> LegalApprovedAsync(Guid id, CancellationToken ct) => Task.FromResult(true);
        public Task<bool> PreparationCompletedAsync(Guid id, CancellationToken ct) => Task.FromResult(true);
        public Task<Guid?> AdministratorAsync(Guid id, CancellationToken ct) => Task.FromResult<Guid?>(Actor);
        public void Add(object entity)
        {
        }

        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
        public void Clear()
        {
        }

        public Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, Func<Exception, Task<T>> concurrency, Func<Exception, Task<T>> update) => work();
    }

    private static (Tenant, TenantSubscription) Provisioning(bool pending = false)
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HHDN_CT", "Hiep hoi Can Tho", Actor, T0);
        tenant.StartProvisioning(T0);
        var sub = TenantSubscription.CreateInitial(tenant.TenantId, Guid.NewGuid(), BillingPeriod.YEARLY, T0);
        sub.ConfirmVerifiedPayment(Guid.NewGuid(), T0);
        if (!pending)
            sub.Activate(T0, BillingPeriod.YEARLY);
        return (tenant, sub);
    }

    [Fact, UnitCase("FN-012-03", "UTCID01", "N", Pre = "Tenant PROVISIONING; paid subscription; schemas ready", Input = "complete provisioning", Return = "Tenant ACTIVE, ActivatedAt=T0, WasAlreadyActive=false")]
    public async Task FN012_03_UTCID01_CompleteProvisioning_Activates()
    {
        var(tenant, sub) = Provisioning(pending: true);
        var result = await new TenantProvisioningService(new Activation(tenant, sub), new Storage(), new FixedClock()).CompleteAsync(tenant.TenantId, default);
        Assert.Equal("ACTIVE", result.TenantStatus);
        Assert.False(result.WasAlreadyActive);
    }

    [Fact, UnitCase("FN-012-03", "UTCID02", "A", Pre = "Schema provisioning fails in one service", Input = "complete provisioning", Return = "Tenant stays PROVISIONING (never activated before storage ready)", Exception = "ServiceUnavailableException")]
    public async Task FN012_03_UTCID02_StorageFails_NotActivated()
    {
        var(tenant, sub) = Provisioning(pending: true);
        var activation = new Activation(tenant, sub);
        await Assert.ThrowsAsync<ServiceUnavailableException>(() => new TenantProvisioningService(activation, new Storage(fail: true), new FixedClock()).CompleteAsync(tenant.TenantId, default));
        Assert.False(activation.Called);
        Assert.Equal(TenantStatus.PROVISIONING, tenant.Status);
    }

    [Fact, UnitCase("FN-012-03", "UTCID03", "A", Pre = "Tenant still PENDING (payment not verified)", Input = "Activate()", Return = "Status PENDING", Exception = "DomainValidationException")]
    public void FN012_03_UTCID03_ActivateFromPending_Rejected()
    {
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "HHDN_X", "Hiep hoi X", Actor, T0);
        Assert.Throws<DomainValidationException>(() => tenant.Activate(T0));
        Assert.Equal(TenantStatus.PENDING, tenant.Status);
    }

    [Fact, UnitCase("FN-012-03", "UTCID04", "B", Pre = "Tenant already ACTIVE", Input = "Activate() again", Return = "false; version unchanged (idempotent)")]
    public void FN012_03_UTCID04_ActivateTwice_Idempotent()
    {
        var tenant = Seed.ActiveTenant();
        var version = tenant.Version;
        Assert.False(tenant.Activate(T0));
        Assert.Equal(version, tenant.Version);
    }

    // FN-012-04 Submit and track the association legal dossier
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7 legal dossier");
    private static AssociationVerificationHandlers Legal(bool superAdmin = false) => new(null!, superAdmin ? TestAccount.SuperAdmin() : new TestAccount(), new AllowAllAccess(), new FixedClock(), null!, new DocumentCatalog());
    private sealed class AllowAllAccess : ITenantAccessAuthorizer
    {
        public void EnsureTenantAccess(Guid tenantId, string permissionCode)
        {
        }
    }

    [Fact, UnitCase("FN-012-04", "UTCID01", "N", Pre = "Dossier DRAFT due yesterday; SUBMITTED dossier", Input = "state flags at T0", Return = "DRAFT open+editable+overdue; SUBMITTED open, not editable, not overdue")]
    public void FN012_04_UTCID01_DossierStateFlags()
    {
        var draft = new AssociationVerification
        {
            Status = AssociationVerificationStatus.DRAFT,
            DueAt = T0.AddDays(-1)
        };
        var submitted = new AssociationVerification
        {
            Status = AssociationVerificationStatus.SUBMITTED,
            DueAt = T0.AddDays(-1)
        };
        Assert.True(draft.IsOpen && draft.IsEditable && draft.IsOverdue(T0));
        Assert.True(submitted.IsOpen);
        Assert.False(submitted.IsEditable || submitted.IsOverdue(T0));
    }

    [Fact, UnitCase("FN-012-04", "UTCID02", "A", Pre = "Association uploads a document", Input = "mediaType=application/pdf; content='not a pdf'", Return = "Nothing stored", Exception = "ApplicationValidationException LEGAL_DOCUMENT_INVALID")]
    public async Task FN012_04_UTCID02_Upload_ForgedPdf_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Legal().UploadAsync(Guid.NewGuid(), null, "ESTABLISHMENT", "quyet-dinh.pdf", "application/pdf", Encoding.ASCII.GetBytes("not a pdf at all"), default));
        Assert.Equal("LEGAL_DOCUMENT_INVALID", ex.Code);
    }

    [Fact, UnitCase("FN-012-04", "UTCID03", "B", Pre = "Max file size 5 MB", Input = "PDF of 5 MB + 1 byte", Return = "Nothing stored", Exception = "ApplicationValidationException LEGAL_DOCUMENT_INVALID")]
    public async Task FN012_04_UTCID03_Upload_OverMaxSize_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Legal().UploadAsync(Guid.NewGuid(), null, "ESTABLISHMENT", "lon.pdf", "application/pdf", new byte[AssociationVerificationHandlers.MaximumFileBytes + 1], default));
        Assert.Equal("LEGAL_DOCUMENT_INVALID", ex.Code);
    }

    [Fact, UnitCase("FN-012-04", "UTCID04", "A", Pre = "Type BUSINESS_REGISTRATION_CERTIFICATE not shown to associations", Input = "documentType=BUSINESS_REGISTRATION_CERTIFICATE", Return = "Nothing stored", Exception = "ConflictException DOCUMENT_TYPE_NOT_ACTIVE")]
    public async Task FN012_04_UTCID04_Upload_TypeNotForAssociations_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ConflictException>(() => Legal().UploadAsync(Guid.NewGuid(), null, "BUSINESS_REGISTRATION_CERTIFICATE", "dkdn.pdf", "application/pdf", Pdf, default));
        Assert.Equal("DOCUMENT_TYPE_NOT_ACTIVE", ex.Code);
    }

    [Fact, UnitCase("FN-012-04", "UTCID05", "A", Pre = "Actor is Super Admin", Input = "act on the association dossier", Return = "Refused (SA cannot submit for the association)", Exception = "ForbiddenException")]
    public async Task FN012_04_UTCID05_SuperAdminCannotSubmit()
    {
        var service = Legal(superAdmin: true);
        Assert.Throws<ForbiddenException>(() => service.Association(Guid.NewGuid(), write: true));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.OnboardingTenantAsync(Guid.NewGuid(), default));
    }

    // FN-012-05 Review the association legal dossier
    [Fact, UnitCase("FN-012-05", "UTCID01", "A", Pre = "Actor is an association operator", Input = "approve dossier", Return = "No decision", Exception = "ForbiddenException")]
    public async Task FN012_05_UTCID01_Approve_NotSuperAdmin_Forbidden() => await Assert.ThrowsAsync<ForbiddenException>(() => Legal().ApproveAsync(Guid.NewGuid(), new AssociationVerificationDecision { Version = 1 }, default));
    [Fact, UnitCase("FN-012-05", "UTCID02", "A", Pre = "SA opens review queue", Input = "status=PENDING (unknown)", Return = "No list", Exception = "ApplicationValidationException INVALID_STATUS")]
    public async Task FN012_05_UTCID02_Queue_UnknownStatus_Rejected()
    {
        var ex = await Assert.ThrowsAsync<ApplicationValidationException>(() => Legal(superAdmin: true).QueueAsync("PENDING", default));
        Assert.Equal("INVALID_STATUS", ex.Code);
    }

    [Fact, UnitCase("FN-012-05", "UTCID03", "N", Pre = "Dossier decided", Input = "APPROVED / NEED_MORE_INFO dossiers", Return = "APPROVED closed and read-only; NEED_MORE_INFO editable again by the association")]
    public void FN012_05_UTCID03_DecisionStates()
    {
        var approved = new AssociationVerification
        {
            Status = AssociationVerificationStatus.APPROVED
        };
        var moreInfo = new AssociationVerification
        {
            Status = AssociationVerificationStatus.NEED_MORE_INFO,
            DueAt = T0.AddDays(1)
        };
        Assert.False(approved.IsOpen || approved.IsEditable);
        Assert.True(moreInfo.IsEditable);
        Assert.False(moreInfo.IsOverdue(T0));
    }

    [Fact, UnitCase("FN-012-05", "UTCID04", "N", Pre = "Association suspended for an overdue dossier", Input = "approval restores the association", Return = "Tenant ACTIVE again")]
    public void FN012_05_UTCID04_ApprovalRestoresSuspendedAssociation()
    {
        var tenant = Seed.ActiveTenant();
        tenant.Suspend(Actor, "Quá hạn bổ sung hồ sơ pháp lý theo yêu cầu", T0);
        Assert.True(tenant.Restore(Actor, "Hồ sơ pháp lý bổ sung đã được duyệt.", T0.AddDays(1)));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
    }

    // FN-013-01 Look up associations and operational status
    [Fact, UnitCase("FN-013-01", "UTCID01", "N", Pre = "Association ACTIVE with subdomain set", Input = "read operational flags", Return = "CanManageSubdomain=true; ProvisionedAt and ActivatedAt set")]
    public void FN013_01_UTCID01_ActiveAssociation_OperationalFlags()
    {
        var tenant = Seed.ActiveTenant();
        Assert.True(tenant.CanManageSubdomain());
        Assert.NotNull(tenant.ActivatedAt);
    }

    [Fact, UnitCase("FN-013-01", "UTCID02", "N", Pre = "Association PENDING", Input = "read operational flags", Return = "CanManageSubdomain=false")]
    public void FN013_01_UTCID02_PendingAssociation_NotOperational() => Assert.False(Tenant.CreatePending(Guid.NewGuid(), "HH_P", "Hiep hoi P", Actor, T0).CanManageSubdomain());
    [Fact, UnitCase("FN-013-01", "UTCID03", "N", Pre = "ACTIVE association without subdomain, short name 'HHDN Hòa Bình'", Input = "get subdomain view", Return = "SuggestedSubdomain=hhdn-hoa-binh")]
    public async Task FN013_01_UTCID03_Subdomain_Suggestion()
    {
        var store = new SiteStore
        {
            Subdomain = new TenantSubdomainView(Guid.NewGuid(), "HHDN_HB", null, 3, "HHDN Hòa Bình", null, true)
        };
        var view = await new TenantSiteHandlers(store, new SiteSettings(), new FixedClock()).Handle(new GetTenantSubdomainQuery(Guid.NewGuid()), default);
        Assert.Equal("hhdn-hoa-binh", view.SuggestedSubdomain);
    }

    [Fact, UnitCase("FN-013-01", "UTCID04", "A", Pre = "Suggested label already taken", Input = "get subdomain view (short name taken, code free)", Return = "Falls back to tenant code slug hhdn-hb")]
    public async Task FN013_01_UTCID04_Subdomain_Suggestion_FallsBackToCode()
    {
        var store = new SiteStore
        {
            Subdomain = new TenantSubdomainView(Guid.NewGuid(), "HHDN_HB", null, 3, "HHDN Hòa Bình", null, true)
        };
        store.Taken.Add("hhdn-hoa-binh");
        var view = await new TenantSiteHandlers(store, new SiteSettings(), new FixedClock()).Handle(new GetTenantSubdomainQuery(Guid.NewGuid()), default);
        Assert.Equal("hhdn-hb", view.SuggestedSubdomain);
    }

    // FN-013-02 Suspend, restore or reactivate
    [Fact, UnitCase("FN-013-02", "UTCID01", "N", Pre = "Association ACTIVE", Input = "Suspend(reason='Kiem tra vi pham')", Return = "Status SUSPENDED")]
    public void FN013_02_UTCID01_Suspend_Active()
    {
        var tenant = Seed.ActiveTenant();
        Assert.True(tenant.Suspend(Actor, "Kiem tra vi pham", T0));
        Assert.Equal(TenantStatus.SUSPENDED, tenant.Status);
    }

    [Fact, UnitCase("FN-013-02", "UTCID02", "N", Pre = "Association SUSPENDED", Input = "Restore(reason='Da khac phuc')", Return = "Status ACTIVE")]
    public void FN013_02_UTCID02_Restore_Suspended()
    {
        var tenant = Seed.ActiveTenant();
        tenant.Suspend(Actor, "Kiem tra", T0);
        Assert.True(tenant.Restore(Actor, "Da khac phuc", T0));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
    }

    [Fact, UnitCase("FN-013-02", "UTCID03", "A", Pre = "Association PENDING", Input = "Restore()", Return = "Status PENDING", Exception = "DomainValidationException")]
    public void FN013_02_UTCID03_Restore_Pending_Rejected() => Assert.Throws<DomainValidationException>(() => Tenant.CreatePending(Guid.NewGuid(), "HH_Q", "Hiep hoi Q", Actor, T0).Restore(Actor, "x", T0));
    [Fact, UnitCase("FN-013-02", "UTCID04", "N", Pre = "Association CLOSED", Input = "Reactivate()", Return = "Status ACTIVE; ClosedAt cleared")]
    public void FN013_02_UTCID04_Reactivate_Closed()
    {
        var tenant = Seed.ActiveTenant();
        tenant.StartClosing(Actor, T0);
        tenant.Close(Actor, T0);
        Assert.True(tenant.Reactivate(Actor, T0));
        Assert.Null(tenant.ClosedAt);
    }

    [Fact, UnitCase("FN-013-02", "UTCID05", "A", Pre = "Actor principal has no account id", Input = "suspend via TenantOperationsService", Return = "Repository not called", Exception = "ForbiddenException")]
    public async Task FN013_02_UTCID05_Suspend_WithoutAccount_Forbidden()
    {
        var repo = new RecordingOperations();
        var service = new TenantOperationsService(repo, new AllowAllAccess(), new TestAccount { AccountId = null }, new FixedClock());
        await Assert.ThrowsAsync<ForbiddenException>(() => service.ChangeSuspensionAsync(Guid.NewGuid(), true, new TenantSuspensionRequest { Version = 1, Reason = "x" }, default));
        Assert.Empty(repo.Calls);
    }

    // FN-013-03 Start closing and close an association
    [Fact, UnitCase("FN-013-03", "UTCID01", "N", Pre = "Association ACTIVE", Input = "StartClosing()", Return = "Status CLOSING")]
    public void FN013_03_UTCID01_StartClosing()
    {
        var tenant = Seed.ActiveTenant();
        Assert.True(tenant.StartClosing(Actor, T0));
        Assert.Equal(TenantStatus.CLOSING, tenant.Status);
    }

    [Fact, UnitCase("FN-013-03", "UTCID02", "N", Pre = "Association CLOSING", Input = "Close()", Return = "Status CLOSED; ClosedAt=T0")]
    public void FN013_03_UTCID02_Close()
    {
        var tenant = Seed.ActiveTenant();
        tenant.StartClosing(Actor, T0);
        Assert.True(tenant.Close(Actor, T0));
        Assert.Equal(TenantStatus.CLOSED, tenant.Status);
    }

    [Fact, UnitCase("FN-013-03", "UTCID03", "A", Pre = "Association ACTIVE (not CLOSING)", Input = "Close()", Return = "Status ACTIVE", Exception = "DomainValidationException")]
    public void FN013_03_UTCID03_CloseWithoutClosing_Rejected()
    {
        var tenant = Seed.ActiveTenant();
        Assert.Throws<DomainValidationException>(() => tenant.Close(Actor, T0));
        Assert.Equal(TenantStatus.ACTIVE, tenant.Status);
    }

    [Fact, UnitCase("FN-013-03", "UTCID04", "A", Pre = "Association CLOSED", Input = "Suspend()", Return = "Status CLOSED", Exception = "DomainValidationException")]
    public void FN013_03_UTCID04_SuspendClosed_Rejected()
    {
        var tenant = Seed.ActiveTenant();
        tenant.StartClosing(Actor, T0);
        tenant.Close(Actor, T0);
        Assert.Throws<DomainValidationException>(() => tenant.Suspend(Actor, "x", T0));
    }
}
