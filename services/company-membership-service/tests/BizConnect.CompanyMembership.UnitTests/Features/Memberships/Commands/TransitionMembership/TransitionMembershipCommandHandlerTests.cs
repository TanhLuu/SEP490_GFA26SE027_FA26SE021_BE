using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Memberships.Commands.TransitionMembership;

namespace BizConnect.CompanyMembership.UnitTests.Features.Memberships.Commands.TransitionMembership;

/// <summary>
/// An association may suspend or terminate a membership only through valid transitions. Termination ends paid terms and voids unpaid purchases only with explicit consent.
/// </summary>
[Trait("Scope", "Core")]
public sealed class TransitionMembershipCommandHandlerTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v => v.Version).First();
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
    private MembershipPackageSubscription PendingPurchase(Membership member)
    {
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
            PurchaseKind = PackagePurchaseKind.NEW_PURCHASE,
            BillingInvoiceId = Guid.NewGuid()
        });
        member.BillingInvoiceId = term.BillingInvoiceId; member.PackageId = Offer.PackageId;
        _w.Billing.Invoices[term.SubscriptionId] = new(term.BillingInvoiceId!.Value, TestData.TenantId, "MEMBERSHIP_FEE", term.SubscriptionId, "COMPANY", TestData.CompanyId, "TENANT", TestData.TenantId, term.DueAt, "ISSUED");
        return term;
    }
    private MembershipLifecycleActions Lifecycle() => new(_w.Store, _w.Actor, _w.Clock, _w.Store, _w.Members(), new MembershipDisplayReaderActions(_w.Store, _w.Clock));

    private Task<MembershipView> Terminate(Membership row, bool cancelPending) =>
        new TransitionMembershipCommandHandler(Lifecycle(), _w.Actions(), _w.Store, _w.Actor).Handle(
            new(TestData.TenantId, row.MembershipId, MembershipStatus.CANCELLED,
                new() { Version = row.Version, Reason = "Không còn đáp ứng điều lệ", CancelPendingPurchase = cancelPending }), default);

    [Trait("Type", "N")]
    [Theory]
    [InlineData(MembershipStatus.CANCELLED)]
    [InlineData(MembershipStatus.SUSPENDED)]
    public async Task OnlyTerminationEndsThePaidTerm(MembershipStatus target)
    {
        TestData.ApprovedBusiness(_w.Store);
        var member = TestData.Member(_w.Store);
        var paid = _w.Store.Rows<MembershipPackageSubscription>().Single();
        var invoice = paid.BillingInvoiceId;

        await new TransitionMembershipCommandHandler(Lifecycle(), _w.Actions(), _w.Store, _w.Actor).Handle(
            new(TestData.TenantId, member.MembershipId, target,
                new() { Version = member.Version, Reason = "Theo quyết định hiệp hội" }), default);

        Assert.Equal(target == MembershipStatus.CANCELLED ? TestData.Now : (DateTimeOffset?)null, paid.ReplacedAt);
        Assert.Equal(PackageSubscriptionStatus.PAID, paid.Status);
        Assert.Equal(invoice, paid.BillingInvoiceId);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OpenPurchaseBlocksTerminationWithoutConsent()
    {
        var member = PendingMember();
        PendingPurchase(member);

        await Expect.Failure(() => Terminate(member, false), "MEMBERSHIP_PAYMENT_IN_PROGRESS");
        Assert.Equal(MembershipStatus.PENDING_FEE, _w.Store.Rows<Membership>().Single().Status);
        Assert.Empty(_w.Billing.Cancellations);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task TerminationVoidsUnpaidPurchaseFirst()
    {
        var member = PendingMember();
        var term = PendingPurchase(member);

        var result = await Terminate(member, true);

        Assert.Equal(MembershipStatus.CANCELLED, result.Status);
        Assert.Equal(PackageSubscriptionStatus.VOID, _w.Store.Rows<MembershipPackageSubscription>().Single().Status);
        Assert.Equal(term.SubscriptionId, Assert.Single(_w.Billing.Cancellations).Source);
        Assert.Contains(_w.Store.Rows<MembershipHistory>(), h => h.EventType == "TERMINATED");
    }
}
