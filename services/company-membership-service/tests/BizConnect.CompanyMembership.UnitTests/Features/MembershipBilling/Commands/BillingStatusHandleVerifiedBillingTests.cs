using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipBilling.Commands;

// FN-028-05 Apply verified billing and maintain membership terms
public sealed class BillingStatusHandleVerifiedBillingTests
{
    private readonly FakeCompanyStore _store=new();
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
    private BillingInvoiceEvent Message(MembershipPackageSubscription term)
    {
        var payload=new InvoiceStatusChangedV1(term.BillingInvoiceId!.Value,"MEMBERSHIP_FEE",term.SubscriptionId,TestData.TenantId,"COMPANY",TestData.CompanyId,"TENANT",TestData.TenantId,"ISSUED","PAID",TestData.Now);
        return new(Guid.NewGuid(),MembershipBillingRules.StatusChanged,1,JsonSerializer.Serialize(payload,BillingInvoiceStatusHandlerActions.Json),TestData.Now);
    }

    private Task<BillingEventResult> Apply(BillingInvoiceEvent message, int? retry = null) =>
        new BillingStatusHandleVerifiedBillingCommandHandler(BillingActions(), _store, _clock, _billing).Handle(new(message, retry), default);

    [Fact, UnitCase("FN-028-05", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request; then replay the same request",
        Return = "Expected result and side effects; replay does not repeat the state change or side effects", Exception = "None")]
    public async Task FN028_05_UTCID03_ActivatesPaidMembershipOnceAcrossSameAndNewDeliveryIds()
    {
        var term = PendingPurchase();
        Invoice(term, "PAID");
        var message = Message(term);

        var result = await Apply(message);
        var replay = await Apply(message);

        Assert.True(result.Processed);
        Assert.True(replay.Duplicate);
        Assert.Equal(MembershipStatus.ACTIVE, _store.Rows<Membership>().Single().Status);
        Assert.Equal(PackageSubscriptionStatus.PAID, _store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Single(_store.Rows<OutboxMessage>());
        Assert.Single(_store.Rows<MembershipHistory>());
        Assert.Equal(1, _store.Saves);
        var end = _store.Rows<Membership>().Single().EndsAt;

        Assert.True((await Apply(message with { EventId = Guid.NewGuid() })).Processed);
        Assert.Equal(end, _store.Rows<Membership>().Single().EndsAt);
        Assert.Single(_store.Rows<OutboxMessage>());
        Assert.Single(_store.Rows<MembershipHistory>());
        Assert.Equal(2, _store.Rows<InboxMessage>().Count());
    }

    [Fact, UnitCase("FN-028-05", "UTCID04", "A", Pre = "Event says PAID but authoritative invoice is ISSUED", Input = "Valid request",
        Return = "No paid entitlement; failed inbox retained", Exception = "None")]
    public async Task FN028_05_UTCID04_EventCannotOverrideCurrentBillingEvidence()
    {
        var term = PendingPurchase();

        var result = await Apply(Message(term));

        Assert.False(result.Processed);
        Assert.Equal("BILLING_CURRENT_PAID_EVIDENCE_REQUIRED", result.ErrorCode);
        Assert.Equal(InboxStatus.FAILED, Assert.Single(_store.Rows<InboxMessage>()).Status);
        Assert.Equal(MembershipStatus.PENDING_FEE, _store.Rows<Membership>().Single().Status);
        Assert.Empty(_store.Rows<OutboxMessage>());
    }
}
