using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Commands;

// FN-030-02 Suspend, restore or terminate a member (AA)
public sealed class TransitionMembershipTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly TestClock _clock=new();
    private readonly FakeBilling _billing=new();
    private FakeMemberships Members() => new(_store);
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_store); TestData.Package(_store);
        return _store.Seed(new Membership { MembershipId=Guid.NewGuid(),TenantId=TestData.TenantId,CompanyId=TestData.CompanyId,SourceType=MembershipSourceType.ADMIN_IMPORT,Status=MembershipStatus.PENDING_FEE,CreatedAt=TestData.Now.AddDays(-1),UpdatedAt=TestData.Now.AddDays(-1),Version=1 });
    }
    private Membership ActiveMember() { TestData.ApprovedBusiness(_store); return TestData.Member(_store); }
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
    private MembershipDisplayReaderActions Display() => new(_store,_clock);
    private MembershipLifecycleActions Lifecycle() => new(_store,_actor,_clock,_store,Members(),Display());

    private Task<MembershipView> Execute(Membership row, MembershipStatus target = MembershipStatus.SUSPENDED, long? version = null) =>
        new TransitionMembershipCommandHandler(Lifecycle(), _store, _actor).Handle(new(TestData.TenantId, row.MembershipId, target, new() { Version = version ?? row.Version, Reason = "Association compliance review" }), default);

    [Fact, UnitCase("FN-030-02", "UTCID06", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_02_UTCID06_SuspendsMemberWithVersionedAuditAndNotice()
    {
        var row = ActiveMember();

        var result = await Execute(row);

        Assert.Equal((MembershipStatus.SUSPENDED, 3L), (result.Status, result.Version));
        Assert.Equal("SUSPENDED", Assert.Single(_store.Rows<MembershipHistory>()).EventType);
        Assert.Equal(MembershipNotifications.StatusChanged, Assert.Single(_store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _store.Saves);
    }
}
