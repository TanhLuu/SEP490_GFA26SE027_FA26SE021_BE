using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

/// <summary>Additional FN-025…031 cases so each function meets the 100 test cases/KLOC norm.</summary>
public sealed partial class MembershipTests
{
    private Task<MembershipApplicationView> Apply(Company company) => _h.Applications().CreateAsync(company.CompanyId, new ApplicationCreateInput { TenantId = T }, default);

    // FN-025-01
    [Fact, UnitCase("FN-025-01", "UTCID05", "A", Pre = "Company SUSPENDED", Input = "create application to T1",
        Return = "No application", Exception = "BusinessException 409 COMPANY_NOT_ACTIVE")]
    public async Task FN025_01_UTCID05_SuspendedCompany()
        => Assert.Equal("COMPANY_NOT_ACTIVE", (await Fails(() => Apply(_h.ApprovedCompany(status: CompanyStatus.SUSPENDED)))).Code);

    [Fact, UnitCase("FN-025-01", "UTCID06", "A", Pre = "DRAFT application to T1 already open", Input = "create another application to T1",
        Return = "Only one application", Exception = "BusinessException 409 MEMBERSHIP_APPLICATION_ALREADY_EXISTS")]
    public async Task FN025_01_UTCID06_OpenApplicationExists()
    {
        var company = _h.ApprovedCompany();
        await Apply(company);
        Assert.Equal("MEMBERSHIP_APPLICATION_ALREADY_EXISTS", (await Fails(() => Apply(company))).Code);
        Assert.Single(_h.Store.All<MembershipApplication>());
    }

    [Fact, UnitCase("FN-025-01", "UTCID07", "A", Pre = "Application already SUBMITTED", Input = "submit again",
        Return = "Status SUBMITTED", Exception = "BusinessException 409 INVALID_APPLICATION_TRANSITION")]
    public async Task FN025_01_UTCID07_SubmitTwice()
    {
        var company = _h.ApprovedCompany();
        var draft = await Apply(company);
        var submitted = await _h.Applications().SubmitAsync(draft.Application.ApplicationId, new VersionCommand { Version = draft.Application.Version }, default);
        Assert.Equal("INVALID_APPLICATION_TRANSITION", (await Fails(() => _h.Applications().SubmitAsync(draft.Application.ApplicationId,
            new VersionCommand { Version = submitted.Application.Version }, default))).Code);
    }

    [Fact, UnitCase("FN-025-01", "UTCID08", "B", Pre = "DRAFT application version N", Input = "submit with version N+1",
        Return = "Stays DRAFT", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN025_01_UTCID08_SubmitStale()
    {
        var draft = await Apply(_h.ApprovedCompany());
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => _h.Applications().SubmitAsync(draft.Application.ApplicationId,
            new VersionCommand { Version = draft.Application.Version + 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-025-01", "UTCID09", "A", Pre = "Actor does not own the company", Input = "create application to T1",
        Return = "No application", Exception = "BusinessException 403 COMPANY_OWNER_REQUIRED")]
    public async Task FN025_01_UTCID09_NotOwner()
        => Assert.Equal("COMPANY_OWNER_REQUIRED", (await Fails(() => Apply(_h.ApprovedCompany(owned: false)))).Code);

    [Fact, UnitCase("FN-025-01", "UTCID10", "N", Pre = "Owner of ACTIVE company", Input = "create application to T1",
        Return = "Application DRAFT for T1 recorded with the applicant account")]
    public async Task FN025_01_UTCID10_DraftCreated()
    {
        var view = await Apply(_h.ApprovedCompany());
        Assert.Equal(MembershipApplicationStatus.DRAFT, view.Application.Status);
        Assert.Equal(_h.Actor.AccountId, view.Application.SubmittedByAccountId);
    }

    // FN-025-02
    [Fact, UnitCase("FN-025-02", "UTCID06", "B", Pre = "AA of T1; application version 1", Input = "approve version=0 (stale)",
        Return = "Status SUBMITTED", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN025_02_UTCID06_ApproveStale()
    {
        var app = Submitted(_h.ApprovedCompany(owned: false));
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => _h.Approvals().ApproveAsync(T, app.ApplicationId, new VersionCommand { Version = 0 }, default))).Code);
    }

    [Fact, UnitCase("FN-025-02", "UTCID07", "A", Pre = "Application already REJECTED", Input = "approve",
        Return = "Status REJECTED", Exception = "BusinessException 409 INVALID_APPLICATION_TRANSITION")]
    public async Task FN025_02_UTCID07_ApproveRejected()
    {
        var app = Submitted(_h.ApprovedCompany(owned: false));
        app.Status = MembershipApplicationStatus.REJECTED;
        Assert.Equal("INVALID_APPLICATION_TRANSITION", (await Fails(() => _h.Approvals().ApproveAsync(T, app.ApplicationId, new VersionCommand { Version = 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-025-02", "UTCID08", "A", Pre = "Applicant company SUSPENDED after submitting", Input = "approve",
        Return = "No membership", Exception = "BusinessException 409 COMPANY_NOT_ACTIVE")]
    public async Task FN025_02_UTCID08_ApproveSuspendedCompany()
    {
        var app = Submitted(_h.ApprovedCompany(owned: false, status: CompanyStatus.SUSPENDED));
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Fails(() => _h.Approvals().ApproveAsync(T, app.ApplicationId, new VersionCommand { Version = 1 }, default))).Code);
        Assert.Empty(_h.Store.All<Membership>());
    }

    [Fact, UnitCase("FN-025-02", "UTCID09", "A", Pre = "Application id unknown", Input = "approve",
        Return = "No data", Exception = "BusinessException 404 APPLICATION_NOT_FOUND")]
    public async Task FN025_02_UTCID09_ApproveUnknown()
    {
        _h.Actor.Tenant = T;
        Assert.Equal("APPLICATION_NOT_FOUND", (await Fails(() => _h.Approvals().ApproveAsync(T, Guid.NewGuid(), new VersionCommand { Version = 1 }, default))).Code);
    }

    // FN-026-01
    private Company Invitable()
    {
        var company = _h.ApprovedCompany(owned: false);
        _h.Owners.CompaniesWithOwner.Add(company.CompanyId);
        _h.Actor.Tenant = T;
        return company;
    }

    [Fact, UnitCase("FN-026-01", "UTCID05", "N", Pre = "Invitation created with clientRequestId R1", Input = "create again with the same R1",
        Return = "Same invitation returned; only one stored")]
    public async Task FN026_01_UTCID05_IdempotentRequest()
    {
        var company = Invitable();
        var input = new InvitationCreateInput { CompanyId = company.CompanyId, ClientRequestId = Guid.NewGuid() };
        var first = await _h.Invitations().CreateAsync(T, input, default);
        var second = await _h.Invitations().CreateAsync(T, input, default);
        Assert.Equal(first.Invitation.InvitationId, second.Invitation.InvitationId);
        Assert.Single(_h.Store.All<MembershipInvitation>());
    }

    [Fact, UnitCase("FN-026-01", "UTCID06", "A", Pre = "Invitation created with clientRequestId R1 and no expiry", Input = "R1 again with expiresAt=T0+7d",
        Return = "No second invitation", Exception = "BusinessException 409 INVITATION_REQUEST_ID_CONFLICT")]
    public async Task FN026_01_UTCID06_RequestIdConflict()
    {
        var company = Invitable();
        var id = Guid.NewGuid();
        await _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId, ClientRequestId = id }, default);
        Assert.Equal("INVITATION_REQUEST_ID_CONFLICT", (await Fails(() => _h.Invitations().CreateAsync(T,
            new InvitationCreateInput { CompanyId = company.CompanyId, ClientRequestId = id, ExpiresAt = _h.T0.AddDays(7) }, default))).Code);
    }

    [Fact, UnitCase("FN-026-01", "UTCID07", "A", Pre = "AA of T1", Input = "clientRequestId = Guid.Empty",
        Return = "No invitation", Exception = "BusinessException 400 INVALID_CLIENT_REQUEST_ID")]
    public async Task FN026_01_UTCID07_EmptyRequestId()
    {
        var company = Invitable();
        Assert.Equal("INVALID_CLIENT_REQUEST_ID", (await Fails(() => _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId, ClientRequestId = Guid.Empty }, default))).Code);
    }

    [Fact, UnitCase("FN-026-01", "UTCID08", "A", Pre = "AA of T1", Input = "companyId = Guid.Empty",
        Return = "No invitation", Exception = "BusinessException 400 INVALID_COMPANY_ID")]
    public async Task FN026_01_UTCID08_EmptyCompany()
    {
        Invitable();
        Assert.Equal("INVALID_COMPANY_ID", (await Fails(() => _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = Guid.Empty }, default))).Code);
    }

    [Fact, UnitCase("FN-026-01", "UTCID09", "A", Pre = "Target company SUSPENDED", Input = "invite company",
        Return = "No invitation", Exception = "BusinessException 409 COMPANY_NOT_ACTIVE")]
    public async Task FN026_01_UTCID09_SuspendedCompany()
    {
        var company = Invitable();
        company.Status = CompanyStatus.SUSPENDED;
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Fails(() => _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId }, default))).Code);
    }

    [Fact, UnitCase("FN-026-01", "UTCID10", "A", Pre = "Actor is AA of another association", Input = "invite company into T1",
        Return = "No invitation", Exception = "BusinessException 403 ASSOCIATION_ADMIN_REQUIRED")]
    public async Task FN026_01_UTCID10_OtherAssociation()
    {
        var company = Invitable();
        _h.Actor.Tenant = Guid.NewGuid();
        Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Fails(() => _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId }, default))).Code);
    }

    [Fact, UnitCase("FN-026-01", "UTCID11", "A", Pre = "Invitation already CANCELLED", Input = "cancel again",
        Return = "Status CANCELLED", Exception = "BusinessException 409 INVALID_INVITATION_TRANSITION")]
    public async Task FN026_01_UTCID11_CancelTwice()
    {
        var company = Invitable();
        var view = await _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId }, default);
        await _h.Invitations().CancelAsync(T, view.Invitation.InvitationId, default);
        Assert.Equal("INVALID_INVITATION_TRANSITION", (await Fails(() => _h.Invitations().CancelAsync(T, view.Invitation.InvitationId, default))).Code);
    }

    [Fact, UnitCase("FN-026-01", "UTCID12", "A", Pre = "Invitation id unknown", Input = "AA cancels",
        Return = "No data", Exception = "BusinessException 404 INVITATION_NOT_FOUND")]
    public async Task FN026_01_UTCID12_CancelUnknown()
    {
        _h.Actor.Tenant = T;
        Assert.Equal("INVITATION_NOT_FOUND", (await Fails(() => _h.Invitations().CancelAsync(T, Guid.NewGuid(), default))).Code);
    }

    [Fact, UnitCase("FN-026-01", "UTCID13", "N", Pre = "AA of T1", Input = "invite company",
        Return = "Delivery outbox message stored with the invitation id")]
    public async Task FN026_01_UTCID13_OutboxStored()
    {
        var company = Invitable();
        var view = await _h.Invitations().CreateAsync(T, new InvitationCreateInput { CompanyId = company.CompanyId }, default);
        Assert.Contains(_h.Store.All<OutboxMessage>(), m => m.AggregateId == view.Invitation.InvitationId);
    }

    // FN-027-01
    [Fact, UnitCase("FN-027-01", "UTCID06", "A", Pre = "Cycle must be MONTHLY or YEARLY", Input = "billingCycle=WEEKLY",
        Return = "No package", Exception = "BusinessException 400 INVALID_PACKAGE_CYCLE")]
    public async Task FN027_01_UTCID06_InvalidCycle()
    {
        _h.Actor.Tenant = T;
        Assert.Equal("INVALID_PACKAGE_CYCLE", (await Fails(() => _h.Catalog().WritePackageAsync(T, null, Pkg(cycle: "WEEKLY"), default))).Code);
    }

    // FN-028-01
    private Task<PackagePurchaseResult> Buy(Company company, Membership member, Guid versionId, Guid? request = null)
        => _h.Packages().PurchaseAsync(company.CompanyId, member.MembershipId, new PackagePurchaseInput { PackageVersionId = versionId, ClientRequestId = request ?? Guid.NewGuid() }, default);

    [Fact, UnitCase("FN-028-01", "UTCID07", "A", Pre = "Member PENDING_FEE", Input = "clientRequestId = Guid.Empty",
        Return = "No term", Exception = "BusinessException 400 INVALID_PACKAGE_PURCHASE")]
    public async Task FN028_01_UTCID07_EmptyRequestId()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        Assert.Equal("INVALID_PACKAGE_PURCHASE", (await Fails(() => Buy(company, member, version.PackageVersionId, Guid.Empty))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID08", "A", Pre = "Member SUSPENDED", Input = "purchase",
        Return = "No term", Exception = "BusinessException 409 MEMBERSHIP_PURCHASE_NOT_ALLOWED")]
    public async Task FN028_01_UTCID08_SuspendedMember()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.SUSPENDED);
        Assert.Equal("MEMBERSHIP_PURCHASE_NOT_ALLOWED", (await Fails(() => Buy(company, member, version.PackageVersionId))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID09", "A", Pre = "Member PENDING_FEE; company SUSPENDED", Input = "purchase",
        Return = "No term", Exception = "BusinessException 409 COMPANY_NOT_ACTIVE")]
    public async Task FN028_01_UTCID09_SuspendedCompany()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        company.Status = CompanyStatus.SUSPENDED;
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Fails(() => Buy(company, member, version.PackageVersionId))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID10", "A", Pre = "Package version id unknown", Input = "purchase",
        Return = "No term", Exception = "BusinessException 404 PACKAGE_VERSION_NOT_FOUND")]
    public async Task FN028_01_UTCID10_UnknownVersion()
    {
        var (company, member, _) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        Assert.Equal("PACKAGE_VERSION_NOT_FOUND", (await Fails(() => Buy(company, member, Guid.NewGuid()))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID11", "A", Pre = "Package INACTIVE", Input = "purchase its version",
        Return = "No term", Exception = "BusinessException 409 PACKAGE_OFFER_NOT_AVAILABLE")]
    public async Task FN028_01_UTCID11_InactivePackage()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        _h.Store.All<MembershipPackage>().Single().Status = ActiveStatus.INACTIVE;
        Assert.Equal("PACKAGE_OFFER_NOT_AVAILABLE", (await Fails(() => Buy(company, member, version.PackageVersionId))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID12", "A", Pre = "Request R1 already used for package A", Input = "R1 again for package B",
        Return = "Only the first term", Exception = "BusinessException 409 PURCHASE_IDEMPOTENCY_CONFLICT")]
    public async Task FN028_01_UTCID12_IdempotencyConflict()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        var (_, other) = _h.Package(2_000_000m);
        var request = Guid.NewGuid();
        await Buy(company, member, version.PackageVersionId, request);
        Assert.Equal("PURCHASE_IDEMPOTENCY_CONFLICT", (await Fails(() => Buy(company, member, other.PackageVersionId, request))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID13", "A", Pre = "Actor does not own the company", Input = "purchase",
        Return = "No term", Exception = "BusinessException 403 COMPANY_OWNER_REQUIRED")]
    public async Task FN028_01_UTCID13_NotOwner()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        _h.Actor.Company = Guid.NewGuid();
        Assert.Equal("COMPANY_OWNER_REQUIRED", (await Fails(() => Buy(company, member, version.PackageVersionId))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID14", "A", Pre = "ACTIVE member", Input = "renew with expectedSubscriptionId = Guid.Empty",
        Return = "No term", Exception = "BusinessException 400 RENEWAL_PREVIEW_REQUIRED")]
    public async Task FN028_01_UTCID14_RenewWithoutPreview()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.ACTIVE, _h.T0.AddDays(20));
        Assert.Equal("RENEWAL_PREVIEW_REQUIRED", (await Fails(() => _h.Packages().RenewAsync(company.CompanyId, member.MembershipId,
            new RenewMembershipPackageInput(version.PackageVersionId, Guid.Empty, Guid.NewGuid()), default))).Code);
    }

    [Fact, UnitCase("FN-028-01", "UTCID15", "A", Pre = "Prepaid next term exists", Input = "activate now without accepting loss",
        Return = "Next term unchanged", Exception = "BusinessException 400 REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED")]
    public async Task FN028_01_UTCID15_ActivateWithoutConsent()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.ACTIVE, _h.T0.AddDays(20));
        var next = _h.PaidTerm(member, version.PackageVersionId, _h.T0.AddDays(20), _h.T0.AddDays(50), MembershipPackageOperation.CHANGE_PLAN);
        Assert.Equal("REMAINING_TIME_LOSS_ACCEPTANCE_REQUIRED", (await Fails(() => _h.Packages().ActivateNowAsync(company.CompanyId, member.MembershipId,
            next.SubscriptionId, new ApplyMembershipPackageInput(false), default))).Code);
        Assert.Equal(_h.T0.AddDays(20), next.StartsAt);
    }

    // FN-028-03
    private async Task<(Company Company, Membership Member, Guid TermId)> PendingPurchase()
    {
        var (company, member, version) = PurchaseSetup(MembershipStatus.PENDING_FEE);
        var result = await Buy(company, member, version.PackageVersionId);
        return (company, member, result.Purchase.Subscription.SubscriptionId);
    }

    [Fact, UnitCase("FN-028-03", "UTCID04", "A", Pre = "Member has no such purchase", Input = "cancel unknown subscription",
        Return = "No data", Exception = "BusinessException 404 PACKAGE_SUBSCRIPTION_NOT_FOUND")]
    public async Task FN028_03_UTCID04_CancelUnknown()
    {
        var (company, member, _) = await PendingPurchase();
        Assert.Equal("PACKAGE_SUBSCRIPTION_NOT_FOUND", (await Fails(() => _h.Packages().CancelAsync(company.CompanyId, member.MembershipId, Guid.NewGuid(), default))).Code);
    }

    [Fact, UnitCase("FN-028-03", "UTCID05", "A", Pre = "Actor does not own the company", Input = "cancel pending purchase",
        Return = "Status PENDING", Exception = "BusinessException 403 COMPANY_OWNER_REQUIRED")]
    public async Task FN028_03_UTCID05_CancelNotOwner()
    {
        var (company, member, term) = await PendingPurchase();
        _h.Actor.Company = Guid.NewGuid();
        Assert.Equal("COMPANY_OWNER_REQUIRED", (await Fails(() => _h.Packages().CancelAsync(company.CompanyId, member.MembershipId, term, default))).Code);
    }

    [Fact, UnitCase("FN-028-03", "UTCID06", "A", Pre = "Membership belongs to another company", Input = "owner cancels its purchase",
        Return = "No data", Exception = "BusinessException 404 MEMBERSHIP_NOT_FOUND")]
    public async Task FN028_03_UTCID06_CancelForeignMembership()
    {
        var (company, _, term) = await PendingPurchase();
        var foreign = _h.Member(Guid.NewGuid(), MembershipStatus.PENDING_FEE);
        Assert.Equal("MEMBERSHIP_NOT_FOUND", (await Fails(() => _h.Packages().CancelAsync(company.CompanyId, foreign.MembershipId, term, default))).Code);
    }

    [Fact, UnitCase("FN-028-03", "UTCID07", "B", Pre = "Purchase already cancelled (VOID)", Input = "cancel again",
        Return = "Still VOID; only one PACKAGE_VOID history row")]
    public async Task FN028_03_UTCID07_CancelTwiceIsIdempotent()
    {
        var (company, member, term) = await PendingPurchase();
        await _h.Packages().CancelAsync(company.CompanyId, member.MembershipId, term, default);
        var again = await _h.Packages().CancelAsync(company.CompanyId, member.MembershipId, term, default);
        Assert.Equal(PackageSubscriptionStatus.VOID, again.Subscription.Status);
        Assert.Single(_h.Store.All<MembershipHistory>(), x => x.EventType == "PACKAGE_VOID");
    }

    [Fact, UnitCase("FN-028-03", "UTCID08", "N", Pre = "PENDING purchase", Input = "owner cancels",
        Return = "Billing asked to cancel this purchase; history reason = buyer cancelled")]
    public async Task FN028_03_UTCID08_CancelReason()
    {
        var (company, member, term) = await PendingPurchase();
        await _h.Packages().CancelAsync(company.CompanyId, member.MembershipId, term, default);
        Assert.Equal([term], _h.Billing.Cancelled);
        Assert.Contains(_h.Store.All<MembershipHistory>(), x => x.EventType == "PACKAGE_VOID" && x.Reason == PackageVoidReasons.BuyerCancelled);
    }

    [Fact, UnitCase("FN-028-03", "UTCID09", "A", Pre = "Billing has lost the invoice of the purchase", Input = "cancel",
        Return = "Status PENDING", Exception = "BusinessException 503 BILLING_INVOICE_NOT_FOUND")]
    public async Task FN028_03_UTCID09_InvoiceMissing()
    {
        var (company, member, term) = await PendingPurchase();
        _h.Billing.Invoices.Clear();
        Assert.Equal("BILLING_INVOICE_NOT_FOUND", (await Fails(() => _h.Packages().CancelAsync(company.CompanyId, member.MembershipId, term, default))).Code);
    }

    [Fact, UnitCase("FN-028-03", "UTCID10", "A", Pre = "Billing returns a different invoice id for the purchase", Input = "cancel",
        Return = "Status PENDING", Exception = "BusinessException 409 BILLING_CORRELATION_CONFLICT")]
    public async Task FN028_03_UTCID10_InvoiceMismatch()
    {
        var (company, member, term) = await PendingPurchase();
        _h.Billing.Invoices[term] = _h.Billing.Invoices[term] with { InvoiceId = Guid.NewGuid() };
        Assert.Equal("BILLING_CORRELATION_CONFLICT", (await Fails(() => _h.Packages().CancelAsync(company.CompanyId, member.MembershipId, term, default))).Code);
        Assert.Empty(_h.Billing.Cancelled);
    }

    [Fact, UnitCase("FN-028-03", "UTCID11", "A", Pre = "Member has no such purchase", Input = "retry unknown subscription",
        Return = "No data", Exception = "BusinessException 404 PACKAGE_SUBSCRIPTION_NOT_FOUND")]
    public async Task FN028_03_UTCID11_RetryUnknown()
    {
        var (company, member, _) = await PendingPurchase();
        Assert.Equal("PACKAGE_SUBSCRIPTION_NOT_FOUND", (await Fails(() => _h.Packages().RetryAsync(company.CompanyId, member.MembershipId, Guid.NewGuid(), default))).Code);
    }

    [Fact, UnitCase("FN-028-03", "UTCID12", "A", Pre = "Actor does not own the company", Input = "retry invoice",
        Return = "No data", Exception = "BusinessException 403 COMPANY_OWNER_REQUIRED")]
    public async Task FN028_03_UTCID12_RetryNotOwner()
    {
        var (company, member, term) = await PendingPurchase();
        _h.Actor.Company = Guid.NewGuid();
        Assert.Equal("COMPANY_OWNER_REQUIRED", (await Fails(() => _h.Packages().RetryAsync(company.CompanyId, member.MembershipId, term, default))).Code);
    }

    [Fact, UnitCase("FN-028-03", "UTCID13", "B", Pre = "PENDING purchase with invoice issued", Input = "retry twice",
        Return = "Billing keeps exactly one invoice for the purchase")]
    public async Task FN028_03_UTCID13_RetryCreatesNoSecondInvoice()
    {
        var (company, member, term) = await PendingPurchase();
        await _h.Packages().RetryAsync(company.CompanyId, member.MembershipId, term, default);
        await _h.Packages().RetryAsync(company.CompanyId, member.MembershipId, term, default);
        Assert.Single(_h.Billing.Invoices);
    }

    [Fact, UnitCase("FN-028-03", "UTCID14", "N", Pre = "AA of T1; member has a PENDING purchase", Input = "association cancels it",
        Return = "VOID; business notified of the reason")]
    public async Task FN028_03_UTCID14_AssociationCancel()
    {
        var (_, member, term) = await PendingPurchase();
        _h.Actor.Tenant = T;
        var view = await _h.Packages().AssociationCancelAsync(T, member.MembershipId, term, default);
        Assert.Equal(PackageSubscriptionStatus.VOID, view.Subscription.Status);
        Assert.Contains(_h.Store.All<OutboxMessage>(), m => m.EventType == MembershipNotifications.StatusChanged);
    }

    [Fact, UnitCase("FN-028-03", "UTCID15", "A", Pre = "Actor is AA of another association", Input = "association cancels the T1 purchase",
        Return = "Status PENDING", Exception = "BusinessException 403 ASSOCIATION_ADMIN_REQUIRED")]
    public async Task FN028_03_UTCID15_AssociationCancelOtherTenant()
    {
        var (_, member, term) = await PendingPurchase();
        _h.Actor.Tenant = Guid.NewGuid();
        Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Fails(() => _h.Packages().AssociationCancelAsync(T, member.MembershipId, term, default))).Code);
    }

    [Fact, UnitCase("FN-028-03", "UTCID16", "A", Pre = "Member belongs to another association", Input = "AA of T2 cancels it through T2",
        Return = "No data", Exception = "BusinessException 404 MEMBERSHIP_NOT_FOUND")]
    public async Task FN028_03_UTCID16_AssociationCancelForeignMember()
    {
        var (_, member, term) = await PendingPurchase();
        var other = Guid.NewGuid();
        _h.Actor.Tenant = other;
        Assert.Equal("MEMBERSHIP_NOT_FOUND", (await Fails(() => _h.Packages().AssociationCancelAsync(other, member.MembershipId, term, default))).Code);
    }

    // FN-029-01
    [Fact, UnitCase("FN-029-01", "UTCID06", "B", Pre = "Percent discount must be below 100", Input = "PERCENT 100",
        Return = "No promotion", Exception = "BusinessException 400 INVALID_PROMOTION_DISCOUNT")]
    public async Task FN029_01_UTCID06_PercentHundred()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        Assert.Equal("INVALID_PROMOTION_DISCOUNT", (await Fails(() => _h.Promotions().CreateAsync(T, Promo(package.PackageId, value: 100), default))).Code);
    }

    [Fact, UnitCase("FN-029-01", "UTCID07", "A", Pre = "AA of T1", Input = "applies to neither new purchase nor renewal",
        Return = "No promotion", Exception = "BusinessException 400 PROMOTION_PURCHASE_KIND_REQUIRED")]
    public async Task FN029_01_UTCID07_NoPurchaseKind()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        var input = Promo(package.PackageId);
        Assert.Equal("PROMOTION_PURCHASE_KIND_REQUIRED", (await Fails(() => _h.Promotions().CreateAsync(T, new PromotionInput { PackageId = input.PackageId, Name = input.Name,
            DiscountType = input.DiscountType, DiscountValue = input.DiscountValue, MaxDiscountAmount = input.MaxDiscountAmount, EndsAt = input.EndsAt }, default))).Code);
    }

    [Fact, UnitCase("FN-029-01", "UTCID08", "A", Pre = "AA of T1", Input = "endsAt = T0-1d (already past)",
        Return = "No promotion", Exception = "BusinessException 400 INVALID_PROMOTION_PERIOD")]
    public async Task FN029_01_UTCID08_PastPeriod()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        Assert.Equal("INVALID_PROMOTION_PERIOD", (await Fails(() => _h.Promotions().CreateAsync(T, Promo(package.PackageId, ends: _h.T0.AddDays(-1)), default))).Code);
    }

    // FN-029-02
    [Fact, UnitCase("FN-029-02", "UTCID05", "A", Pre = "Promotion id unknown", Input = "end now",
        Return = "No data", Exception = "BusinessException 404 PROMOTION_NOT_FOUND")]
    public async Task FN029_02_UTCID05_EndUnknown()
    {
        _h.Actor.Tenant = T;
        Assert.Equal("PROMOTION_NOT_FOUND", (await Fails(() => _h.Promotions().EndAsync(T, Guid.NewGuid(), default))).Code);
    }

    [Fact, UnitCase("FN-029-02", "UTCID06", "A", Pre = "Scheduled promotion of T1; actor AA of T2", Input = "delete from T1",
        Return = "Promotion kept", Exception = "BusinessException 403 ASSOCIATION_ADMIN_REQUIRED")]
    public async Task FN029_02_UTCID06_DeleteOtherTenant()
    {
        var (package, _) = _h.Package();
        _h.Actor.Tenant = T;
        var created = await _h.Promotions().CreateAsync(T, Promo(package.PackageId, starts: _h.T0.AddDays(5)), default);
        _h.Actor.Tenant = Guid.NewGuid();
        Assert.Equal("ASSOCIATION_ADMIN_REQUIRED", (await Fails(() => _h.Promotions().DeleteAsync(T, created.Promotion.PromotionId, default))).Code);
        Assert.Single(_h.Store.All<MembershipPackagePromotion>());
    }

    // FN-030-02
    [Fact, UnitCase("FN-030-02", "UTCID05", "B", Pre = "Member ACTIVE version 0", Input = "suspend with version 1 (stale)",
        Return = "Status ACTIVE", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN030_02_UTCID05_SuspendStale()
    {
        var member = _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        _h.Actor.Tenant = T;
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => _h.Lifecycle().TransitionAsync(T, member.MembershipId, MembershipStatus.SUSPENDED,
            new MembershipActionInput { Reason = "No hoi phi", Version = 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-030-02", "UTCID06", "A", Pre = "Member ACTIVE", Input = "suspend with empty reason",
        Return = "Status ACTIVE", Exception = "BusinessException 400 REASON_REQUIRED")]
    public async Task FN030_02_UTCID06_SuspendWithoutReason()
    {
        var member = _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        _h.Actor.Tenant = T;
        Assert.Equal(400, (await Fails(() => _h.Lifecycle().TransitionAsync(T, member.MembershipId, MembershipStatus.SUSPENDED,
            new MembershipActionInput { Reason = " ", Version = 0 }, default))).Status);
        Assert.Equal(MembershipStatus.ACTIVE, member.Status);
    }

    [Fact, UnitCase("FN-030-02", "UTCID07", "A", Pre = "Member id unknown", Input = "restore",
        Return = "No data", Exception = "BusinessException 404 MEMBERSHIP_NOT_FOUND")]
    public async Task FN030_02_UTCID07_RestoreUnknown()
    {
        _h.Actor.Tenant = T;
        Assert.Equal("MEMBERSHIP_NOT_FOUND", (await Fails(() => _h.Lifecycle().RestoreAsync(T, Guid.NewGuid(), new VersionCommand { Version = 0 }, default))).Code);
    }

    // FN-030-03
    [Fact, UnitCase("FN-030-03", "UTCID05", "A", Pre = "Actor does not own the company", Input = "leave",
        Return = "Status ACTIVE", Exception = "BusinessException 403 COMPANY_OWNER_REQUIRED")]
    public async Task FN030_03_UTCID05_LeaveNotOwner()
    {
        var company = _h.ApprovedCompany(owned: false);
        var member = _h.Member(company.CompanyId, MembershipStatus.ACTIVE);
        Assert.Equal("COMPANY_OWNER_REQUIRED", (await Fails(() => _h.Lifecycle().LeaveAsync(company.CompanyId, member.MembershipId, new VersionCommand { Version = 0 }, default))).Code);
    }

    [Fact, UnitCase("FN-030-03", "UTCID06", "B", Pre = "Membership ACTIVE version 0", Input = "leave with version 1 (stale)",
        Return = "Status ACTIVE", Exception = "BusinessException 409 CONCURRENCY_CONFLICT")]
    public async Task FN030_03_UTCID06_LeaveStale()
    {
        var company = _h.ApprovedCompany();
        var member = _h.Member(company.CompanyId, MembershipStatus.ACTIVE);
        Assert.Equal("CONCURRENCY_CONFLICT", (await Fails(() => _h.Lifecycle().LeaveAsync(company.CompanyId, member.MembershipId, new VersionCommand { Version = 1 }, default))).Code);
    }

    [Fact, UnitCase("FN-030-03", "UTCID07", "A", Pre = "Membership belongs to another company", Input = "owner leaves it",
        Return = "No data", Exception = "BusinessException 404 MEMBERSHIP_NOT_FOUND")]
    public async Task FN030_03_UTCID07_LeaveForeign()
    {
        var company = _h.ApprovedCompany();
        var member = _h.Member(Guid.NewGuid(), MembershipStatus.ACTIVE);
        Assert.Equal("MEMBERSHIP_NOT_FOUND", (await Fails(() => _h.Lifecycle().LeaveAsync(company.CompanyId, member.MembershipId, new VersionCommand { Version = 0 }, default))).Code);
    }
}
