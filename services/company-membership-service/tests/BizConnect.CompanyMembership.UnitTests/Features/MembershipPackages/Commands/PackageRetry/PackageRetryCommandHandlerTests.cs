using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Commands.PackageRetry;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Commands.PackageRetry;

/// <summary>
/// Retrying invoice provisioning must correlate the billing result with the purchase. A mismatched invoice is not attached.
/// </summary>
[Trait("Scope", "Core")]
public sealed class PackageRetryCommandHandlerTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private Membership PendingMember()
    {
        TestData.ApprovedBusiness(_w.Store); TestData.Package(_w.Store);
        return _w.Store.Seed(new Membership
        {
            MembershipId = Guid.NewGuid(),
            TenantId = TestData.TenantId,
            CompanyId = TestData.CompanyId,
            SourceType = MembershipSourceType.ADMIN_IMPORT,
            Status = MembershipStatus.PENDING_FEE,
            CreatedAt = TestData.Now.AddDays(-1),
            UpdatedAt = TestData.Now.AddDays(-1),
            Version = 1
        });
    }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v => v.Version).First();
    private MembershipPackageSubscription PendingPurchase(bool invoiced = true)
    {
        var member = PendingMember();
        var term = _w.Store.Seed(new MembershipPackageSubscription
        {
            SubscriptionId = Guid.NewGuid(),
            MembershipId = member.MembershipId,
            PackageVersionId = Offer.PackageVersionId,
            ClientRequestId = Guid.NewGuid(),
            Status = PackageSubscriptionStatus.PENDING,
            DueAt = TestData.Now.AddDays(1),
            CreatedAt = TestData.Now,
            Operation = MembershipPackageOperation.PURCHASE,
            PurchaseKind = PackagePurchaseKind.NEW_PURCHASE
        });
        if (invoiced) { term.BillingInvoiceId = Guid.NewGuid(); member.BillingInvoiceId = term.BillingInvoiceId; member.PackageId = Offer.PackageId; Invoice(term, "ISSUED"); }
        return term;
    }
    private void Invoice(MembershipPackageSubscription term, string status)
    {
        term.BillingInvoiceId ??= Guid.NewGuid();
        _w.Billing.Invoices[term.SubscriptionId] = new(term.BillingInvoiceId.Value, TestData.TenantId, "MEMBERSHIP_FEE", term.SubscriptionId, "COMPANY", TestData.CompanyId, "TENANT", TestData.TenantId, term.DueAt, status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task MismatchedInvoiceDoesNotAttachToPurchase()
    {
        var term = PendingPurchase(invoiced: false);
        var member = _w.Store.Rows<Membership>().Single();
        _w.Billing.CreateResult = new(Guid.NewGuid(), Guid.NewGuid(), "MEMBERSHIP_FEE", term.SubscriptionId, "COMPANY", TestData.CompanyId, "TENANT", TestData.TenantId, term.DueAt, "ISSUED");

        var result = await new PackageRetryCommandHandler(_w.Actions(), _w.Store).Handle(new(TestData.CompanyId, member.MembershipId, term.SubscriptionId), default);

        Assert.Equal("BILLING_CORRELATION_CONFLICT", result.InvoiceProvisioningStatus);
        Assert.Null(_w.Store.Rows<MembershipPackageSubscription>().Single().BillingInvoiceId);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RetryAttachesMatchingInvoice()
    {
        var term = PendingPurchase(invoiced: false);
        var member = _w.Store.Rows<Membership>().Single();

        var result = await new PackageRetryCommandHandler(_w.Actions(), _w.Store).Handle(new(TestData.CompanyId, member.MembershipId, term.SubscriptionId), default);

        Assert.Equal("PROVISIONED", result.InvoiceProvisioningStatus);
        Assert.NotNull(_w.Store.Rows<MembershipPackageSubscription>().Single().BillingInvoiceId);
        Assert.Single(_w.Billing.Creates);
        Assert.Equal(1, _w.Store.Saves);
    }
}
