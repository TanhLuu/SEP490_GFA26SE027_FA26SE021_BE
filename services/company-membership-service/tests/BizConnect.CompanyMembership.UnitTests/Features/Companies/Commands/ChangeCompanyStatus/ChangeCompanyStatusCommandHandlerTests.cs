using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Commands.ChangeCompanyStatus;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Commands.ChangeCompanyStatus;

public sealed class ChangeCompanyStatusCommandHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeBilling _billing=new();
    private FakeMemberships Members() => new(_store);
    private BillingInvoiceStatusHandlerActions BillingActions() => new(_store,_clock,_billing,Members());
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_store); TestData.Package(_store);
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.PENDING_FEE,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=1 });
    }
    private MembershipPackageVersion Offer => _store.Rows<MembershipPackageVersion>().OrderByDescending(v=>v.Version).First();
    private MembershipPackageSubscription PendingPurchase(bool invoiced=true)
    {
        var member=PendingMember();
        var term=_store.Seed(new MembershipPackageSubscription { SubscriptionId=Guid.NewGuid(),MembershipId=member.MembershipId,PackageVersionId=Offer.PackageVersionId,ClientRequestId=Guid.NewGuid(),Status=PackageSubscriptionStatus.PENDING,DueAt=TestData.Now.AddDays(1),CreatedAt=TestData.Now,Operation=MembershipPackageOperation.PURCHASE,PurchaseKind=PackagePurchaseKind.NEW_PURCHASE });
        if(invoiced) { term.BillingInvoiceId=Guid.NewGuid(); member.BillingInvoiceId=term.BillingInvoiceId; member.PackageId=Offer.PackageId; Invoice(term,"ISSUED"); }
        return term;
    }
    private void Invoice(MembershipPackageSubscription term,string status)
    {
        term.BillingInvoiceId ??=Guid.NewGuid();
        _billing.Invoices[term.SubscriptionId]=new(term.BillingInvoiceId.Value,TestData.TenantId,"MEMBERSHIP_FEE",term.SubscriptionId,"COMPANY",TestData.CompanyId,"TENANT",TestData.TenantId,term.DueAt,status);
    }

    private Task<CompanyView> Change(bool restore = false, long version = 3) =>
        new ChangeCompanyStatusCommandHandler(new CompanySuspensionActions(BillingActions(), _store, _actor, _clock)).Handle(new(TestData.CompanyId, restore, new() { Version = version, Reason = "Administrative legal review" }), default);

    [Fact]
    public async Task SuspendsVerifiedCompanyAndNotifiesOwners()
    {
        _store.Seed(TestData.Company());

        var result = await Change();

        Assert.Equal((CompanyStatus.SUSPENDED, 4L), (result.Status, result.Version));
        Assert.Equal("Administrative legal review", result.StatusReason);
        Assert.Equal(MembershipNotifications.CompanyStatusChanged, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
    }

    [Fact]
    public async Task RestorationGivesAnOverdueRequestAFreshDeadline()
    {
        _store.Seed(TestData.Company(CompanyStatus.SUSPENDED));
        var request = _store.Seed(new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = TestData.CompanyId, Kind = VerificationCaseKind.REVERIFICATION,
            Status = VerificationCaseStatus.AWAITING_OWNER, SuspendedByCase = true, DueAt = TestData.Now.AddDays(-1), Version = 1 });

        await Change(restore: true);

        var changed = _store.Rows<CompanyVerificationCase>().Single(x => x.CaseId == request.CaseId);
        // The enforcement pass only suspends a request that is overdue and not already owning a suspension.
        Assert.Equal((false, TestData.Now.AddDays(14)), (changed.SuspendedByCase, changed.DueAt));
    }

    [Fact]
    public async Task ManualSuspensionReleasesOnlyThisCompanysVerificationOwnership()
    {
        _store.Seed(TestData.Company());
        var owned = _store.Seed(new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = TestData.CompanyId, SuspendedByCase = true, Version = 1 });
        var other = _store.Seed(new CompanyVerificationCase { CaseId = Guid.NewGuid(), CompanyId = Guid.NewGuid(), SuspendedByCase = true, Version = 1 });

        await Change();

        var changed = _store.Rows<CompanyVerificationCase>().Single(x => x.CaseId == owned.CaseId);
        Assert.False(changed.SuspendedByCase);
        Assert.Equal(2, changed.Version);
        Assert.True(other.SuspendedByCase);
        Assert.Equal(1, other.Version);
    }
}
