using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

/// <summary>FN-025 join applications, FN-026 invitations, FN-027 packages, FN-028 purchases, FN-029 promotions, FN-030 members and reminders.</summary>
public sealed partial class MembershipTests
{
    private readonly CmHarness _h = new();
    private static async Task<BusinessException> Fails(Func<Task> action) => await Assert.ThrowsAsync<BusinessException>(action);
    private Guid T => _h.TenantId;

    // FN-025-01 View options and submit a membership application
    [Fact, UnitCase("FN-025-01", "UTCID01", "N", Pre = "Owner of approved ACTIVE company; association T1 ACTIVE", Input = "create application to T1, then submit version=0",
        Return = "Application SUBMITTED (no membership or fee yet)")]
    public async Task FN025_01_UTCID01_CreateAndSubmit()
    {
        var company = _h.ApprovedCompany();
        var service = _h.Applications();
        var draft = await service.CreateAsync(company.CompanyId, new ApplicationCreateInput { TenantId = T }, default);
        var submitted = await service.SubmitAsync(draft.Application.ApplicationId, new VersionCommand { Version = draft.Application.Version }, default);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, submitted.Application.Status);
        Assert.Empty(_h.Store.All<Membership>());
    }

    [Fact, UnitCase("FN-025-01", "UTCID02", "A", Pre = "Company registration not approved by SA", Input = "create application to T1",
        Return = "No application", Exception = "BusinessException 409 BUSINESS_REGISTRATION_NOT_APPROVED")]
    public async Task FN025_01_UTCID02_NotApprovedCompany_Rejected()
    {
        var company = _h.ApprovedCompany();
        _h.Store.Remove(_h.Store.All<BusinessRegistration>().Single());
        Assert.Equal("BUSINESS_REGISTRATION_NOT_APPROVED", (await Fails(() => _h.Applications().CreateAsync(company.CompanyId, new ApplicationCreateInput { TenantId = T }, default))).Code);
    }

    [Fact, UnitCase("FN-025-01", "UTCID03", "A", Pre = "Company already ACTIVE member of T1", Input = "create application to T1",
        Return = "No application", Exception = "BusinessException 409 MEMBERSHIP_ALREADY_EXISTS")]
    public async Task FN025_01_UTCID03_AlreadyMember_Rejected()
    {
        var company = _h.ApprovedCompany();
        _h.Member(company.CompanyId, MembershipStatus.ACTIVE);
        Assert.Equal("MEMBERSHIP_ALREADY_EXISTS", (await Fails(() => _h.Applications().CreateAsync(company.CompanyId, new ApplicationCreateInput { TenantId = T }, default))).Code);
    }

    [Fact, UnitCase("FN-025-01", "UTCID04", "A", Pre = "Association T1 suspended", Input = "create application to T1",
        Return = "No application", Exception = "BusinessException")]
    public async Task FN025_01_UTCID04_TenantNotActive_Rejected()
    {
        var company = _h.ApprovedCompany();
        _h.Tenants.State = TargetTenantState.NOT_ACTIVE;
        await Fails(() => _h.Applications().CreateAsync(company.CompanyId, new ApplicationCreateInput { TenantId = T }, default));
        Assert.Empty(_h.Store.All<MembershipApplication>());
    }

    // FN-025-02 View and review join applications (AA)
    private MembershipApplication Submitted(Company company)
    {
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), TenantId = T, CompanyId = company.CompanyId, Status = MembershipApplicationStatus.SUBMITTED,
            SubmittedAt = _h.T0.AddDays(-1), CreatedAt = _h.T0.AddDays(-2), UpdatedAt = _h.T0.AddDays(-1), Version = 1 };
        _h.Store.Add(app);
        _h.Actor.Tenant = T;
        return app;
    }

    [Fact, UnitCase("FN-025-02", "UTCID01", "N", Pre = "AA of T1; application SUBMITTED", Input = "approve version=1",
        Return = "Application APPROVED; membership PENDING_FEE (awaiting package selection)", Log = "company.membership.created.v1")]
    public async Task FN025_02_UTCID01_Approve()
    {
        var company = _h.ApprovedCompany(owned: false);
        var app = Submitted(company);
        var result = await _h.Approvals().ApproveAsync(T, app.ApplicationId, new VersionCommand { Version = 1 }, default);
        Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status);
        Assert.Equal(MembershipApplicationStatus.APPROVED, app.Status);
    }

    [Fact, UnitCase("FN-025-02", "UTCID02", "N", Pre = "AA of T1; application SUBMITTED", Input = "reject; reason='Nganh nghe khong phu hop'",
        Return = "Application REJECTED with reason; owner notified", Log = "Join rejected notification")]
    public async Task FN025_02_UTCID02_Reject()
    {
        var company = _h.ApprovedCompany(owned: false);
        var app = Submitted(company);
        var view = await _h.Applications().RejectAsync(T, app.ApplicationId, new ApplicationRejectionInput { Reason = "Nganh nghe khong phu hop", Version = 1 }, default);
        Assert.Equal(MembershipApplicationStatus.REJECTED, view.Application.Status);
    }

    [Fact, UnitCase("FN-025-02", "UTCID03", "A", Pre = "AA of T1; application SUBMITTED", Input = "reject with empty reason",
        Return = "Status SUBMITTED", Exception = "BusinessException 400 REASON_REQUIRED")]
    public async Task FN025_02_UTCID03_RejectWithoutReason()
    {
        var company = _h.ApprovedCompany(owned: false);
        var app = Submitted(company);
        Assert.Equal("REASON_REQUIRED", (await Fails(() => _h.Applications().RejectAsync(T, app.ApplicationId, new ApplicationRejectionInput { Reason = " ", Version = 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-025-02", "UTCID04", "B", Pre = "Platform plan allows 1 member; 1 ACTIVE member already", Input = "approve version=1",
        Return = "Application SUBMITTED", Exception = "BusinessException 409 MEMBERSHIP_QUOTA_EXCEEDED")]
    public async Task FN025_02_UTCID04_QuotaReached()
    {
        var company = _h.ApprovedCompany(owned: false);
        var app = Submitted(company);
        _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        Assert.Equal("MEMBERSHIP_QUOTA_EXCEEDED", (await Fails(() => _h.Approvals(limit: 1).ApproveAsync(T, app.ApplicationId, new VersionCommand { Version = 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-025-02", "UTCID05", "A", Pre = "Actor is AA of another association", Input = "approve T1 application",
        Return = "Status SUBMITTED", Exception = "BusinessException 403")]
    public async Task FN025_02_UTCID05_OtherAssociation_Forbidden()
    {
        var company = _h.ApprovedCompany(owned: false);
        var app = Submitted(company);
        _h.Actor.Tenant = Guid.NewGuid();
        Assert.Equal(403, (await Fails(() => _h.Approvals().ApproveAsync(T, app.ApplicationId, new VersionCommand { Version = 1 }, default))).Status);
    }

    // FN-026-01 Send, view and cancel join invitations (AA)
    [Fact, UnitCase("FN-026-01", "UTCID01", "N", Pre = "AA of T1; ACTIVE company with an owner account", Input = "invite company; expiresAt=T0+7d",
        Return = "Invitation PENDING; email delivery requested", Log = "company.membership.invitation_email_requested.v1")]
    public async Task FN026_01_UTCID01_Invite()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Owners.CompaniesWithOwner.Add(company.CompanyId);
        _h.Actor.Tenant = T;
        var view = await _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId, ExpiresAt = _h.T0.AddDays(7) }, default);
        Assert.Equal(MembershipInvitationStatus.PENDING, view.EffectiveStatus);
        Assert.Equal(1, _h.Delivery.Calls);
    }

    [Fact, UnitCase("FN-026-01", "UTCID02", "A", Pre = "Company has no active owner account", Input = "invite company",
        Return = "No invitation", Exception = "BusinessException 409 BUSINESS_OWNER_REQUIRED")]
    public async Task FN026_01_UTCID02_NoOwner()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Actor.Tenant = T;
        Assert.Equal("BUSINESS_OWNER_REQUIRED", (await Fails(() => _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId }, default))).Code);
    }

    [Fact, UnitCase("FN-026-01", "UTCID03", "B", Pre = "AA of T1", Input = "expiresAt = T0 (not in the future)",
        Return = "No invitation", Exception = "BusinessException 400 INVALID_INVITATION_EXPIRY")]
    public async Task FN026_01_UTCID03_ExpiryNotInFuture()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Owners.CompaniesWithOwner.Add(company.CompanyId);
        _h.Actor.Tenant = T;
        Assert.Equal("INVALID_INVITATION_EXPIRY", (await Fails(() => _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId, ExpiresAt = _h.Clock.GetUtcNow() }, default))).Code);
    }

    [Fact, UnitCase("FN-026-01", "UTCID04", "N", Pre = "PENDING invitation of T1", Input = "AA cancels it",
        Return = "Status CANCELLED")]
    public async Task FN026_01_UTCID04_Cancel()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Owners.CompaniesWithOwner.Add(company.CompanyId);
        _h.Actor.Tenant = T;
        var service = _h.Invitations();
        var view = await service.CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId }, default);
        Assert.Equal(MembershipInvitationStatus.CANCELLED, (await service.CancelAsync(T, view.Invitation.InvitationId, default)).Invitation.Status);
    }

    // FN-026-02 Accept or decline an invitation (Business)
    private MembershipInvitation Invitation(Company company, DateTimeOffset? expiresAt = null, MembershipInvitationStatus status = MembershipInvitationStatus.PENDING)
    {
        var invitation = new MembershipInvitation { InvitationId = Guid.NewGuid(), TenantId = T, CompanyId = company.CompanyId, Status = status,
            ExpiresAt = expiresAt?.ToUniversalTime(), InvitedByAccountId = Guid.NewGuid(), CreatedAt = _h.T0.AddDays(-1) };
        _h.Store.Add(invitation);
        return invitation;
    }

    [Fact, UnitCase("FN-026-02", "UTCID01", "N", Pre = "PENDING invitation valid until T0+3d", Input = "owner accepts",
        Return = "Invitation ACCEPTED; join application created already SUBMITTED")]
    public async Task FN026_02_UTCID01_Accept()
    {
        var company = _h.ApprovedCompany();
        var invitation = Invitation(company, _h.T0.AddDays(3));
        var view = await _h.Invitations().AcceptAsync(company.CompanyId, invitation.InvitationId, default);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, view.Application.Application.Status);
        Assert.Equal(MembershipInvitationStatus.ACCEPTED, invitation.Status);
    }

    [Fact, UnitCase("FN-026-02", "UTCID02", "N", Pre = "PENDING invitation", Input = "owner declines",
        Return = "Status DECLINED; no application")]
    public async Task FN026_02_UTCID02_Decline()
    {
        var company = _h.ApprovedCompany();
        var invitation = Invitation(company, _h.T0.AddDays(3));
        await _h.Invitations().DeclineAsync(company.CompanyId, invitation.InvitationId, default);
        Assert.Equal(MembershipInvitationStatus.DECLINED, invitation.Status);
        Assert.Empty(_h.Store.All<MembershipApplication>());
    }

    [Fact, UnitCase("FN-026-02", "UTCID03", "B", Pre = "Invitation expires exactly at T0", Input = "owner accepts at T0",
        Return = "Invitation marked EXPIRED", Exception = "BusinessException 409 INVITATION_EXPIRED")]
    public async Task FN026_02_UTCID03_AcceptAtExpiry()
    {
        var company = _h.ApprovedCompany();
        var invitation = Invitation(company, _h.T0);
        Assert.Equal("INVITATION_EXPIRED", (await Fails(() => _h.Invitations().AcceptAsync(company.CompanyId, invitation.InvitationId, default))).Code);
        Assert.Equal(MembershipInvitationStatus.EXPIRED, invitation.Status);
    }

    [Fact, UnitCase("FN-026-02", "UTCID04", "A", Pre = "Invitation already ACCEPTED", Input = "accept again",
        Return = "No change", Exception = "BusinessException 409 INVALID_INVITATION_TRANSITION")]
    public async Task FN026_02_UTCID04_RespondTwice()
    {
        var company = _h.ApprovedCompany();
        var invitation = Invitation(company, _h.T0.AddDays(3), MembershipInvitationStatus.ACCEPTED);
        Assert.Equal("INVALID_INVITATION_TRANSITION", (await Fails(() => _h.Invitations().AcceptAsync(company.CompanyId, invitation.InvitationId, default))).Code);
    }

    // FN-027-01 Create and edit membership packages and benefits (AA)
    private static PackageInput Pkg(decimal price = 500_000m, string cycle = "MONTHLY", long? ai = null) => new()
    { Code = "SILVER", Name = "Goi bac", Price = price, BillingCycle = cycle, MeetingRequestsPerMonth = 5, AiQuestionsPerMonth = ai };

    [Fact, UnitCase("FN-027-01", "UTCID01", "N", Pre = "AA of T1", Input = "code=SILVER; price=500,000; MONTHLY; 5 meetings/month",
        Return = "Package ACTIVE with version 1")]
    public async Task FN027_01_UTCID01_CreatePackage()
    {
        _h.Actor.Tenant = T;
        var package = await _h.Catalog().WritePackageAsync(T, null, Pkg(), default);
        Assert.Equal(1, package.CurrentVersion);
        Assert.Equal(ActiveStatus.ACTIVE, package.Status);
    }

    [Fact, UnitCase("FN-027-01", "UTCID02", "N", Pre = "Package SILVER version 1", Input = "edit price=600,000",
        Return = "New version 2 created; old version unchanged")]
    public async Task FN027_01_UTCID02_EditCreatesVersion()
    {
        _h.Actor.Tenant = T;
        var service = _h.Catalog();
        var package = await service.WritePackageAsync(T, null, Pkg(), default);
        await service.WritePackageAsync(T, package.PackageId, Pkg(600_000m), default);
        Assert.Equal(2, package.CurrentVersion);
        Assert.Equal(2, _h.Store.All<MembershipPackageVersion>().Count(v => v.PackageId == package.PackageId));
    }

    [Fact, UnitCase("FN-027-01", "UTCID03", "A", Pre = "Package SILVER MONTHLY", Input = "edit cycle=YEARLY",
        Return = "Cycle unchanged", Exception = "BusinessException 409 PACKAGE_CYCLE_IMMUTABLE")]
    public async Task FN027_01_UTCID03_CycleImmutable()
    {
        _h.Actor.Tenant = T;
        var service = _h.Catalog();
        var package = await service.WritePackageAsync(T, null, Pkg(), default);
        Assert.Equal("PACKAGE_CYCLE_IMMUTABLE", (await Fails(() => service.WritePackageAsync(T, package.PackageId, Pkg(cycle: "YEARLY"), default))).Code);
    }

    [Fact, UnitCase("FN-027-01", "UTCID04", "B", Pre = "Payable range 1,000–50,000,000 VND", Input = "price=999",
        Return = "No package", Exception = "BusinessException 400 PACKAGE_PRICE_OUT_OF_RANGE")]
    public async Task FN027_01_UTCID04_PriceBelowMinimum()
    {
        _h.Actor.Tenant = T;
        Assert.Equal("PACKAGE_PRICE_OUT_OF_RANGE", (await Fails(() => _h.Catalog().WritePackageAsync(T, null, Pkg(999m), default))).Code);
    }

    [Fact, UnitCase("FN-027-01", "UTCID05", "A", Pre = "Platform plan allows 100 AI questions/month", Input = "aiQuestionsPerMonth=101",
        Return = "No package", Exception = "BusinessException 422 AI_QUESTIONS_EXCEED_SAAS_LIMIT")]
    public async Task FN027_01_UTCID05_AiQuestionsAbovePlatformLimit()
    {
        _h.Actor.Tenant = T;
        Assert.Equal("AI_QUESTIONS_EXCEED_SAAS_LIMIT", (await Fails(() => _h.Catalog(aiCeiling: 100).WritePackageAsync(T, null, Pkg(ai: 101), default))).Code);
    }

    // FN-027-02 Activate or deactivate a membership package
    [Fact, UnitCase("FN-027-02", "UTCID01", "N", Pre = "Package ACTIVE in T1", Input = "deactivate",
        Return = "Status INACTIVE")]
    public async Task FN027_02_UTCID01_Deactivate()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        Assert.Equal(ActiveStatus.INACTIVE, (await _h.Catalog().SetPackageActiveAsync(T, package.PackageId, false, default)).Status);
    }

    [Fact, UnitCase("FN-027-02", "UTCID02", "N", Pre = "Package INACTIVE", Input = "activate",
        Return = "Status ACTIVE")]
    public async Task FN027_02_UTCID02_Activate()
    {
        var (package, _) = _h.Package();
        package.Status = ActiveStatus.INACTIVE;
        _h.Actor.Tenant = T;
        Assert.Equal(ActiveStatus.ACTIVE, (await _h.Catalog().SetPackageActiveAsync(T, package.PackageId, true, default)).Status);
    }

    [Fact, UnitCase("FN-027-02", "UTCID03", "A", Pre = "Package belongs to T1; actor is AA of T2", Input = "deactivate from T2",
        Return = "Status ACTIVE", Exception = "BusinessException 404 PACKAGE_NOT_FOUND")]
    public async Task FN027_02_UTCID03_OtherTenantPackage()
    {
        var (package, _) = _h.Package();
        var other = Guid.NewGuid();
        _h.Actor.Tenant = other;
        Assert.Equal("PACKAGE_NOT_FOUND", (await Fails(() => _h.Catalog().SetPackageActiveAsync(other, package.PackageId, false, default))).Code);
        Assert.Equal(ActiveStatus.ACTIVE, package.Status);
    }

    // FN-028-01 Purchase, renew, change package or apply a prepaid term
    private (Company Company, Membership Member, MembershipPackageVersion Version) PurchaseSetup(MembershipStatus status, DateTimeOffset? endsAt = null)
    {
        var company = _h.ApprovedCompany();
        var (package, version) = _h.Package();
        var member = _h.Member(company.CompanyId, status, package.PackageId, endsAt);
        return (company, member, version);
    }

    [Fact, UnitCase("FN-028-01", "UTCID01", "N", Pre = "Member PENDING_FEE; package Goi chuan 1,000,000 MONTHLY", Input = "purchase; clientRequestId=R1",
        Return = "Term PENDING with invoice issued; membership not yet active")]
    public async Task FN028_01_UTCID01_FirstPurchase()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        var result = await _h.Packages().PurchaseAsync(company.CompanyId, member.MembershipId, new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = Guid.NewGuid() }, default);
        Assert.Equal(PackageSubscriptionStatus.PENDING, result.Purchase.Subscription.Status);
        Assert.Equal(MembershipStatus.PENDING_FEE, member.Status);
    }

    [Fact, UnitCase("FN-028-01", "UTCID02", "B", Pre = "Same request already processed", Input = "purchase twice with the same clientRequestId",
        Return = "Only one pending term (idempotent)")]
    public async Task FN028_01_UTCID02_SameRequestIdempotent()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        var input = new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = Guid.NewGuid() };
        await _h.Packages().PurchaseAsync(company.CompanyId, member.MembershipId, input, default);
        await _h.Packages().PurchaseAsync(company.CompanyId, member.MembershipId, input, default);
        Assert.Single(_h.Store.All<MembershipPackageSubscription>());
    }

    [Fact, UnitCase("FN-028-01", "UTCID03", "A", Pre = "Member already has a PENDING purchase", Input = "new purchase with another request id",
        Return = "No second pending term", Exception = "BusinessException PENDING_PACKAGE_PURCHASE_EXISTS")]
    public async Task FN028_01_UTCID03_SecondPending_Rejected()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        await _h.Packages().PurchaseAsync(company.CompanyId, member.MembershipId, new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = Guid.NewGuid() }, default);
        Assert.Equal("PENDING_PACKAGE_PURCHASE_EXISTS", (await Fails(() => _h.Packages().PurchaseAsync(company.CompanyId, member.MembershipId,
            new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = Guid.NewGuid() }, default))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID04", "A", Pre = "ACTIVE member with paid term", Input = "change plan without accepting loss of remaining time",
        Return = "No pending term", Exception = "BusinessException REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED")]
    public async Task FN028_01_UTCID04_ChangePlanWithoutConsent()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.ACTIVE, _h.T0.AddDays(20));
        _h.PaidTerm(member, version.PackageVersionId, _h.T0.AddDays(-10), _h.T0.AddDays(20));
        Assert.Equal("REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED", (await Fails(() => _h.Packages().ChangePlanAsync(company.CompanyId, member.MembershipId,
            new ChangeMembershipPackageInput(version.PackageVersionId, Guid.NewGuid()), default))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID05", "A", Pre = "Renewal preview based on another term", Input = "renew with stale expectedSubscriptionId",
        Return = "No pending term", Exception = "BusinessException RENEWAL_PREVIEW_CHANGED")]
    public async Task FN028_01_UTCID05_StaleRenewalPreview()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.ACTIVE, _h.T0.AddDays(20));
        _h.PaidTerm(member, version.PackageVersionId, _h.T0.AddDays(-10), _h.T0.AddDays(20));
        Assert.Equal("RENEWAL_PREVIEW_CHANGED", (await Fails(() => _h.Packages().RenewAsync(company.CompanyId, member.MembershipId,
            new RenewMembershipPackageInput(version.PackageVersionId, Guid.NewGuid(), Guid.NewGuid()), default))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID06", "N", Pre = "ACTIVE member; next paid term starts T0+20d", Input = "activate the prepaid term now (accept loss)",
        Return = "Prepaid term starts at T0; current term replaced")]
    public async Task FN028_01_UTCID06_ActivatePrepaidNow()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.ACTIVE, _h.T0.AddDays(20));
        var current = _h.PaidTerm(member, version.PackageVersionId, _h.T0.AddDays(-10), _h.T0.AddDays(20));
        var next = _h.PaidTerm(member, version.PackageVersionId, _h.T0.AddDays(20), _h.T0.AddDays(50), MembershipPackageOperation.CHANGE_PLAN);
        await _h.Packages().ActivateNowAsync(company.CompanyId, member.MembershipId, next.SubscriptionId, new ApplyMembershipPackageInput(true), default);
        Assert.Equal(_h.Clock.GetUtcNow(), next.StartsAt);
        Assert.NotNull(current.ReplacedAt);
    }

    // FN-028-02 View purchase history and reconciliation
    [Fact, UnitCase("FN-028-02", "UTCID01", "N", Pre = "Member with one paid term", Input = "history",
        Return = "1 term with its package version")]
    public async Task FN028_02_UTCID01_History()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.ACTIVE, _h.T0.AddDays(20));
        _h.PaidTerm(member, version.PackageVersionId, _h.T0.AddDays(-10), _h.T0.AddDays(20));
        var history = await _h.Packages().HistoryAsync(company.CompanyId, member.MembershipId, default);
        Assert.Equal("Goi chuan", Assert.Single(history).PackageVersion.Name);
    }

    [Fact, UnitCase("FN-028-02", "UTCID02", "A", Pre = "Invoice belongs to another tenant", Input = "correlate invoice with the purchase",
        Return = "Rejected", Exception = "BusinessException BILLING_CORRELATION_CONFLICT")]
    public void FN028_02_UTCID02_InvoiceMismatch()
    {
        var request = new MembershipFeeInvoiceRequestV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _h.T0);
        var invoice = new BillingInvoiceReference(Guid.NewGuid(), Guid.NewGuid(), "MEMBERSHIP_FEE", request.MembershipFeeObligationId, "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt);
        Assert.Equal("BILLING_CORRELATION_CONFLICT", Assert.Throws<BusinessException>(() => MembershipBillingRules.Correlate(invoice, request)).Code);
    }

    [Fact, UnitCase("FN-028-02", "UTCID03", "N", Pre = "Invoice matches source, company and tenant", Input = "correlate",
        Return = "Accepted")]
    public void FN028_02_UTCID03_InvoiceMatches()
    {
        var request = new MembershipFeeInvoiceRequestV1(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), _h.T0);
        MembershipBillingRules.Correlate(new BillingInvoiceReference(Guid.NewGuid(), request.TenantId, "MEMBERSHIP_FEE", request.MembershipFeeObligationId,
            "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt), request);
    }

    [Fact, UnitCase("FN-028-02", "UTCID04", "A", Pre = "Membership belongs to another company", Input = "history of foreign membership",
        Return = "No data", Exception = "BusinessException 403")]
    public async Task FN028_02_UTCID04_ForeignMembership()
    {
        var (company, member, _) = PurchaseSetup(MembershipStatus.ACTIVE);
        _h.Actor.Company = Guid.NewGuid();
        Assert.Equal(403, (await Fails(() => _h.Packages().HistoryAsync(company.CompanyId, member.MembershipId, default))).Status);
    }

    // FN-028-03 Retry invoice generation or cancel unpaid purchase
    [Fact, UnitCase("FN-028-03", "UTCID01", "N", Pre = "PENDING purchase not paid", Input = "cancel",
        Return = "Term cancelled; Billing cancellation requested")]
    public async Task FN028_03_UTCID01_CancelUnpaid()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        var result = await _h.Packages().PurchaseAsync(company.CompanyId, member.MembershipId, new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = Guid.NewGuid() }, default);
        var view = await _h.Packages().CancelAsync(company.CompanyId, member.MembershipId, result.Purchase.Subscription.SubscriptionId, default);
        Assert.NotEqual(PackageSubscriptionStatus.PENDING, view.Subscription.Status);
        Assert.Single(_h.Billing.Cancelled);
    }

    [Fact, UnitCase("FN-028-03", "UTCID02", "A", Pre = "Purchase already PAID", Input = "cancel",
        Return = "Status PAID", Exception = "BusinessException 409 PACKAGE_PURCHASE_NOT_PENDING")]
    public async Task FN028_03_UTCID02_CancelPaid()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.ACTIVE, _h.T0.AddDays(20));
        var paid = _h.PaidTerm(member, version.PackageVersionId, _h.T0.AddDays(-10), _h.T0.AddDays(20));
        Assert.Equal("PACKAGE_PURCHASE_NOT_PENDING", (await Fails(() => _h.Packages().CancelAsync(company.CompanyId, member.MembershipId, paid.SubscriptionId, default))).Code);
    }

    [Fact, UnitCase("FN-028-03", "UTCID03", "N", Pre = "PENDING purchase whose invoice exists", Input = "retry invoice",
        Return = "Same pending term returned with invoice")]
    public async Task FN028_03_UTCID03_RetryInvoice()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        var result = await _h.Packages().PurchaseAsync(company.CompanyId, member.MembershipId, new PackagePurchaseInput { PackageVersionId = version.PackageVersionId, ClientRequestId = Guid.NewGuid() }, default);
        var retried = await _h.Packages().RetryAsync(company.CompanyId, member.MembershipId, result.Purchase.Subscription.SubscriptionId, default);
        Assert.Equal(result.Purchase.Subscription.SubscriptionId, retried.Purchase.Subscription.SubscriptionId);
    }

    // FN-029-01 Create and update promotions (AA)
    private PromotionInput Promo(Guid packageId, PromotionDiscountType type = PromotionDiscountType.PERCENT, decimal value = 20, DateTimeOffset? starts = null, DateTimeOffset? ends = null) => new()
    { PackageId = packageId, Name = "Uu dai mua dau", DiscountType = type, DiscountValue = value, MaxDiscountAmount = 300_000m, AppliesToNewPurchase = true,
      StartsAt = starts, EndsAt = ends ?? _h.T0.AddDays(30) };

    [Fact, UnitCase("FN-029-01", "UTCID01", "N", Pre = "AA of T1; package 1,000,000", Input = "PERCENT 20%, max 300,000, 30 days",
        Return = "Promotion RUNNING")]
    public async Task FN029_01_UTCID01_CreatePercent()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        var view = await _h.Promotions().CreateAsync(T, Promo(package.PackageId), default);
        Assert.Equal("RUNNING", view.State);
    }

    [Fact, UnitCase("FN-029-01", "UTCID02", "N", Pre = "Percent 20% of 2,000,000 with max 1,000,000", Input = "Discount(promotion, 2,000,000)",
        Return = "400,000")]
    public void FN029_01_UTCID02_PercentDiscount()
        => Assert.Equal(400_000m, PromotionRules.Discount(new MembershipPackagePromotion { DiscountType = PromotionDiscountType.PERCENT, DiscountValue = 20, MaxDiscountAmount = 1_000_000m }, 2_000_000m));

    [Fact, UnitCase("FN-029-01", "UTCID03", "B", Pre = "Percent 50% of 2,000,000 with max 300,000", Input = "Discount(promotion, 2,000,000)",
        Return = "300,000 (capped by max discount)")]
    public void FN029_01_UTCID03_PercentCapped()
        => Assert.Equal(300_000m, PromotionRules.Discount(new MembershipPackagePromotion { DiscountType = PromotionDiscountType.PERCENT, DiscountValue = 50, MaxDiscountAmount = 300_000m }, 2_000_000m));

    [Fact, UnitCase("FN-029-01", "UTCID04", "A", Pre = "Running promotion on the package until T0+30d", Input = "second promotion overlapping the period",
        Return = "No promotion", Exception = "BusinessException")]
    public async Task FN029_01_UTCID04_OverlappingPromotion()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        await _h.Promotions().CreateAsync(T, Promo(package.PackageId), default);
        await Fails(() => _h.Promotions().CreateAsync(T, Promo(package.PackageId, ends: _h.T0.AddDays(10)), default));
        Assert.Single(_h.Store.All<MembershipPackagePromotion>());
    }

    [Fact, UnitCase("FN-029-01", "UTCID05", "A", Pre = "Promotion of tenant T2", Input = "applicable promotion for T1 purchase",
        Return = "null (tenant isolation)")]
    public async Task FN029_01_UTCID05_OtherTenantPromotionIgnored()
    {
        var packageId = Guid.NewGuid();
        _h.Store.Add(new MembershipPackagePromotion { PromotionId = Guid.NewGuid(), TenantId = Guid.NewGuid(), PackageId = packageId, Name = "T2",
            DiscountType = PromotionDiscountType.PERCENT, DiscountValue = 10, StartsAt = _h.T0.AddDays(-1), EndsAt = _h.T0.AddDays(10), AppliesToNewPurchase = true });
        Assert.Null(await _h.Promotions().ApplicableAsync(T, packageId, PackagePurchaseKind.NEW_PURCHASE, _h.Clock.GetUtcNow(), default));
    }

    // FN-029-02 End or delete a promotion
    [Fact, UnitCase("FN-029-02", "UTCID01", "N", Pre = "Promotion RUNNING", Input = "end now",
        Return = "EndedAt=T0; state ENDED")]
    public async Task FN029_02_UTCID01_EndRunning()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        var created = await _h.Promotions().CreateAsync(T, Promo(package.PackageId), default);
        var view = await _h.Promotions().EndAsync(T, created.Promotion.PromotionId, default);
        Assert.Equal("ENDED", view.State);
    }

    [Fact, UnitCase("FN-029-02", "UTCID02", "A", Pre = "Promotion scheduled for T0+5d", Input = "end now",
        Return = "Unchanged", Exception = "BusinessException 409 PROMOTION_NOT_RUNNING")]
    public async Task FN029_02_UTCID02_EndScheduled()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        var created = await _h.Promotions().CreateAsync(T, Promo(package.PackageId, starts: _h.T0.AddDays(5)), default);
        Assert.Equal("PROMOTION_NOT_RUNNING", (await Fails(() => _h.Promotions().EndAsync(T, created.Promotion.PromotionId, default))).Code);
    }

    [Fact, UnitCase("FN-029-02", "UTCID03", "N", Pre = "Scheduled promotion without redemptions", Input = "delete",
        Return = "Removed")]
    public async Task FN029_02_UTCID03_DeleteScheduled()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        var created = await _h.Promotions().CreateAsync(T, Promo(package.PackageId, starts: _h.T0.AddDays(5)), default);
        Assert.True(await _h.Promotions().DeleteAsync(T, created.Promotion.PromotionId, default));
        Assert.Empty(_h.Store.All<MembershipPackagePromotion>());
    }

    [Fact, UnitCase("FN-029-02", "UTCID04", "A", Pre = "Promotion already started", Input = "delete",
        Return = "Kept", Exception = "BusinessException 409 PROMOTION_ALREADY_STARTED")]
    public async Task FN029_02_UTCID04_DeleteStarted()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        var created = await _h.Promotions().CreateAsync(T, Promo(package.PackageId), default);
        Assert.Equal("PROMOTION_ALREADY_STARTED", (await Fails(() => _h.Promotions().DeleteAsync(T, created.Promotion.PromotionId, default))).Code);
    }

    // FN-030-01 View member list, profile and history (AA)
    [Fact, UnitCase("FN-030-01", "UTCID01", "N", Pre = "AA of T1; 2 ACTIVE and 1 SUSPENDED members", Input = "status=ACTIVE; page=1; size=20",
        Return = "2 members")]
    public async Task FN030_01_UTCID01_ListActive()
    {
        _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        _h.Member(Guid.NewGuid(), MembershipStatus.SUSPENDED);
        _h.Actor.Tenant = T;
        Assert.Equal(2, (await _h.Lifecycle().ListAsync(T, MembershipStatus.ACTIVE, 1, 20, default)).Total);
    }

    [Fact, UnitCase("FN-030-01", "UTCID02", "N", Pre = "Member with 2 history rows", Input = "history",
        Return = "Rows ordered by time")]
    public async Task FN030_01_UTCID02_History()
    {
        var member = _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        _h.Store.Add(new MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = member.MembershipId, EventType = "ACTIVATED", OccurredAt = _h.T0.AddDays(-5) });
        _h.Store.Add(new MembershipHistory { HistoryId = Guid.NewGuid(), MembershipId = member.MembershipId, EventType = "APPROVED_PENDING_FEE", OccurredAt = _h.T0.AddDays(-9) });
        _h.Actor.Tenant = T;
        var history = await _h.Lifecycle().HistoryAsync(T, member.MembershipId, default);
        Assert.Equal("APPROVED_PENDING_FEE", history[0].EventType);
    }

    [Fact, UnitCase("FN-030-01", "UTCID03", "A", Pre = "AA of T1", Input = "status=(MembershipStatus)99",
        Return = "No data", Exception = "BusinessException 400 INVALID_STATUS")]
    public async Task FN030_01_UTCID03_InvalidStatusFilter()
    {
        _h.Actor.Tenant = T;
        Assert.Equal("INVALID_STATUS", (await Fails(() => _h.Lifecycle().ListAsync(T, (MembershipStatus)99, 1, 20, default))).Code);
    }

    [Fact, UnitCase("FN-030-01", "UTCID04", "A", Pre = "Member belongs to T1; actor AA of T2", Input = "history of the T1 member",
        Return = "No data", Exception = "BusinessException 403")]
    public async Task FN030_01_UTCID04_OtherAssociation()
    {
        var member = _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        _h.Actor.Tenant = Guid.NewGuid();
        Assert.Equal(403, (await Fails(() => _h.Lifecycle().HistoryAsync(T, member.MembershipId, default))).Status);
    }

    // FN-030-02 Suspend, restore or terminate a member (AA)
    [Fact, UnitCase("FN-030-02", "UTCID01", "N", Pre = "AA of T1; member ACTIVE version 0", Input = "suspend; reason='No hoi phi'",
        Return = "Status SUSPENDED; history SUSPENDED", Log = "membership status changed")]
    public async Task FN030_02_UTCID01_Suspend()
    {
        var member = _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        _h.Actor.Tenant = T;
        var result = await _h.Lifecycle().TransitionAsync(T, member.MembershipId, MembershipStatus.SUSPENDED, new MembershipActionInput { Reason = "No hoi phi", Version = 0 }, default);
        Assert.Equal(MembershipStatus.SUSPENDED, result.Status);
        Assert.Contains(_h.Store.All<MembershipHistory>(), h => h.EventType == "SUSPENDED");
    }

    [Fact, UnitCase("FN-030-02", "UTCID02", "N", Pre = "Member SUSPENDED with a paid term still running", Input = "restore version=0",
        Return = "Status ACTIVE")]
    public async Task FN030_02_UTCID02_RestoreWithPaidTerm()
    {
        var (_, version) = _h.Package();
        var member = _h.Member(Guid.NewGuid(), MembershipStatus.SUSPENDED, endsAt: _h.T0.AddDays(20));
        _h.PaidTerm(member, version.PackageVersionId, _h.T0.AddDays(-10), _h.T0.AddDays(20));
        _h.Actor.Tenant = T;
        Assert.Equal(MembershipStatus.ACTIVE, (await _h.Lifecycle().RestoreAsync(T, member.MembershipId, new VersionCommand { Version = 0 }, default)).Status);
    }

    [Fact, UnitCase("FN-030-02", "UTCID03", "A", Pre = "Member ACTIVE", Input = "restore",
        Return = "Status ACTIVE", Exception = "BusinessException 409 INVALID_MEMBERSHIP_TRANSITION")]
    public async Task FN030_02_UTCID03_RestoreActive()
    {
        var member = _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        _h.Actor.Tenant = T;
        Assert.Equal("INVALID_MEMBERSHIP_TRANSITION", (await Fails(() => _h.Lifecycle().RestoreAsync(T, member.MembershipId, new VersionCommand { Version = 0 }, default))).Code);
    }

    [Fact, UnitCase("FN-030-02", "UTCID04", "A", Pre = "Member has a PENDING purchase", Input = "suspend",
        Return = "Status ACTIVE", Exception = "BusinessException 409 MEMBERSHIP_PAYMENT_IN_PROGRESS")]
    public async Task FN030_02_UTCID04_PaymentInProgress()
    {
        var member = _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        _h.Store.Add(new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = member.MembershipId, PackageVersionId = Guid.NewGuid(),
            Status = PackageSubscriptionStatus.PENDING, DueAt = _h.T0.AddDays(1), CreatedAt = _h.T0 });
        _h.Actor.Tenant = T;
        Assert.Equal("MEMBERSHIP_PAYMENT_IN_PROGRESS", (await Fails(() => _h.Lifecycle().TransitionAsync(T, member.MembershipId, MembershipStatus.SUSPENDED,
            new MembershipActionInput { Reason = "x", Version = 0 }, default))).Code);
    }

    // FN-030-03 View membership status, leave or rejoin (Business)
    [Fact, UnitCase("FN-030-03", "UTCID01", "N", Pre = "Owner; membership ACTIVE without pending payment", Input = "leave version=0",
        Return = "Status CANCELLED; history LEFT")]
    public async Task FN030_03_UTCID01_Leave()
    {
        var company = _h.ApprovedCompany();
        var member = _h.Member(company.CompanyId, MembershipStatus.ACTIVE);
        Assert.Equal(MembershipStatus.CANCELLED, (await _h.Lifecycle().LeaveAsync(company.CompanyId, member.MembershipId, new VersionCommand { Version = 0 }, default)).Status);
    }

    [Fact, UnitCase("FN-030-03", "UTCID02", "A", Pre = "Membership already CANCELLED", Input = "leave again",
        Return = "No change", Exception = "BusinessException 409 INVALID_MEMBERSHIP_TRANSITION")]
    public async Task FN030_03_UTCID02_LeaveTwice()
    {
        var company = _h.ApprovedCompany();
        var member = _h.Member(company.CompanyId, MembershipStatus.CANCELLED);
        Assert.Equal("INVALID_MEMBERSHIP_TRANSITION", (await Fails(() => _h.Lifecycle().LeaveAsync(company.CompanyId, member.MembershipId, new VersionCommand { Version = 0 }, default))).Code);
    }

    [Fact, UnitCase("FN-030-03", "UTCID03", "N", Pre = "Left association earlier (CANCELLED)", Input = "apply to join again",
        Return = "New DRAFT application allowed")]
    public async Task FN030_03_UTCID03_RejoinAfterLeaving()
    {
        var company = _h.ApprovedCompany();
        _h.Member(company.CompanyId, MembershipStatus.CANCELLED);
        var view = await _h.Applications().CreateAsync(company.CompanyId, new ApplicationCreateInput { TenantId = T }, default);
        Assert.Equal(MembershipApplicationStatus.DRAFT, view.Application.Status);
    }

    [Fact, UnitCase("FN-030-03", "UTCID04", "A", Pre = "Membership EXPIRED / CANCELLED", Input = "ActiveCapability(status)",
        Return = "false (no member benefits)")]
    public void FN030_03_UTCID04_NoCapabilityWhenNotActive()
    {
        Assert.False(MembershipBillingRules.ActiveCapability(MembershipStatus.EXPIRED));
        Assert.False(MembershipBillingRules.ActiveCapability(MembershipStatus.CANCELLED));
    }

    // FN-030-04 Configure renewal reminder policy
    [Fact, UnitCase("FN-030-04", "UTCID01", "N", Pre = "AA of T1; no policy yet", Input = "daysBefore=[7, 30, 1]; version=0",
        Return = "Policy [30, 7, 1] saved, version 1")]
    public async Task FN030_04_UTCID01_SaveFirstTime()
    {
        _h.Actor.Tenant = T;
        var view = await _h.Reminders().SaveAsync(T, new MembershipReminderInput([7, 30, 1], 0), default);
        Assert.Equal(new[] { 30, 7, 1 }, view.DaysBefore);
        Assert.Equal(1, view.Version);
    }

    [Fact, UnitCase("FN-030-04", "UTCID02", "N", Pre = "AA of T1; no policy", Input = "get policy",
        Return = "Default [7, 1], IsDefault=true")]
    public async Task FN030_04_UTCID02_DefaultPolicy()
    {
        _h.Actor.Tenant = T;
        var view = await _h.Reminders().GetAsync(T, default);
        Assert.True(view.IsDefault);
        Assert.Equal(new[] { 7, 1 }, view.DaysBefore);
    }

    [Fact, UnitCase("FN-030-04", "UTCID03", "B", Pre = "Days allowed 1–60", Input = "daysBefore=[61] then [0]",
        Return = "Rejected", Exception = "BusinessException 400 INVALID_MEMBERSHIP_REMINDER_DAYS")]
    public void FN030_04_UTCID03_DayOutOfRange()
    {
        Assert.Equal("INVALID_MEMBERSHIP_REMINDER_DAYS", Assert.Throws<BusinessException>(() => MembershipReminderService.ValidateDays([61])).Code);
        Assert.Throws<BusinessException>(() => MembershipReminderService.ValidateDays([0]));
    }

    [Fact, UnitCase("FN-030-04", "UTCID04", "B", Pre = "Max 6 distinct days", Input = "7 days, or duplicated [7, 7]",
        Return = "Rejected", Exception = "BusinessException 400 INVALID_MEMBERSHIP_REMINDER_DAYS")]
    public void FN030_04_UTCID04_TooManyOrDuplicate()
    {
        Assert.Throws<BusinessException>(() => MembershipReminderService.ValidateDays([1, 2, 3, 4, 5, 6, 7]));
        Assert.Throws<BusinessException>(() => MembershipReminderService.ValidateDays([7, 7]));
    }
}
