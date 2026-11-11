using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingIssuedHandle;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipBilling.Commands;

// FN-028-01 Purchase, renew, change package immediately or apply a prepaid term
public sealed class BillingIssuedHandleTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestClock _clock=new();
    private readonly FakeBilling _billing=new();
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
        var payload=new MembershipInvoiceIssuedV1(term.BillingInvoiceId!.Value,"INV-001",term.SubscriptionId,TestData.TenantId,TestData.CompanyId,Offer.Price,"ISSUED",TestData.Now,term.DueAt);
        return new(Guid.NewGuid(),BillingInvoiceIssuedHandlerActions.EventType,1,JsonSerializer.Serialize(payload,BillingInvoiceIssuedHandlerActions.Json),TestData.Now);
    }

    private Task<BillingEventResult> Apply(BillingInvoiceEvent message) =>
        new BillingIssuedHandleCommandHandler(new(_store, _billing, _clock), _store, _billing, _clock).Handle(new(message), default);

    [Fact, UnitCase("FN-028-01", "UTCID10", "N", Pre = "Pending purchase", Input = "Invoice-issued event, then the same event again",
        Return = "Event PROCESSED; membership stays PENDING_FEE; replay is Duplicate", Exception = "None")]
    public async Task FN028_01_UTCID10_AcknowledgesIssuedInvoiceIdempotentlyWithoutPaidAccess()
    {
        var term = PendingPurchase();
        var message = Message(term);

        var result = await Apply(message);

        Assert.True(result.Processed);
        Assert.False(result.Duplicate);
        Assert.Equal(InboxStatus.PROCESSED, Assert.Single(_store.Rows<InboxMessage>()).Status);
        Assert.Equal(MembershipStatus.PENDING_FEE, _store.Rows<Membership>().Single().Status);
        Assert.Equal(PackageSubscriptionStatus.PENDING, _store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Empty(_store.Rows<OutboxMessage>());
        Assert.True((await Apply(message)).Duplicate);
        Assert.Single(_store.Rows<InboxMessage>());
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-028-01", "UTCID24", "A", Pre = "Pending purchase", Input = "Invoice-issued event whose envelope time differs from the payload",
        Return = "Event not accepted; nothing saved", Exception = "BusinessException 400 INVALID_INVOICE_ISSUED_EVENT")]
    public async Task FN028_01_UTCID24_DifferentPersistedTimestampIsRejected()
    {
        var term = PendingPurchase();
        var message = Message(term)with
        {
            OccurredAt = TestData.Now.AddTicks(10)
        };

        await Expect.Failure(() => Apply(message), "INVALID_INVOICE_ISSUED_EVENT");
        Assert.Empty(_store.Rows<InboxMessage>());
        Assert.Equal(0, _store.Saves);
    }
}
