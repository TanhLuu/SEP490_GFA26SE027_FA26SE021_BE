using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class MembershipPackageTests
{
    [Fact]
    public async Task OwnerCanCancelUnpaidPurchaseAndSelectAnotherWithoutActivatingMembership()
    {
        var f = new Fixture();
        var purchase = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var invoice = purchase.Purchase.Subscription.BillingInvoiceId;
        var cancelled = await f.Packages.CancelAsync(f.Member.CompanyId, f.Member.MembershipId, purchase.Purchase.Subscription.SubscriptionId, default);
        Assert.Equal(PackageSubscriptionStatus.VOID, cancelled.Subscription.Status); Assert.Null(f.Member.BillingInvoiceId);
        Assert.Equal(PackageVoidReasons.BuyerCancelled, Assert.Single(f.Data.OfType<MembershipHistory>()).Reason);
        Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status); Assert.Equal(invoice, cancelled.Subscription.BillingInvoiceId);
        f.Billing.Status = "ISSUED";
        var replacement = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.NotEqual(cancelled.Subscription.SubscriptionId, replacement.Purchase.Subscription.SubscriptionId);
    }
    [Fact]
    public async Task PaidPurchaseCannotBeCancelledAndBillingFailureKeepsUnpaidSource()
    {
        var f = new Fixture();
        var purchase = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        f.Billing.Status = "PAID";
        await Assert.ThrowsAsync<BusinessException>(() => f.Packages.CancelAsync(f.Member.CompanyId, f.Member.MembershipId, purchase.Purchase.Subscription.SubscriptionId, default));
        Assert.Equal(PackageSubscriptionStatus.PENDING, purchase.Purchase.Subscription.Status); Assert.NotNull(f.Member.BillingInvoiceId);
        purchase.Purchase.Subscription.Status = PackageSubscriptionStatus.PAID;
        Assert.Equal("PACKAGE_PURCHASE_NOT_PENDING", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.CancelAsync(f.Member.CompanyId, f.Member.MembershipId, purchase.Purchase.Subscription.SubscriptionId, default))).Code);
    }
    [Fact]
    public async Task ReconcileLeavesPayableInvoicePendingAndClosesOnlyCurrentVoidedInvoice()
    {
        var f = new Fixture();
        var purchase = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        await f.Packages.ReconcileAsync(f.Member.CompanyId, f.Member.MembershipId, purchase.Purchase.Subscription.SubscriptionId, default);
        Assert.Equal(PackageSubscriptionStatus.PENDING, purchase.Purchase.Subscription.Status);
        f.Billing.Status = "VOID";
        var result = await f.Packages.ReconcileAsync(f.Member.CompanyId, f.Member.MembershipId, purchase.Purchase.Subscription.SubscriptionId, default);
        Assert.Equal(PackageSubscriptionStatus.VOID, result.Subscription.Status); Assert.Null(f.Member.BillingInvoiceId);
    }
    [Fact]
    public async Task ReconciliationActivatesPaidPurchaseWithoutBrokerAndLateDeliveryDoesNotExtendItAgain()
    {
        var f = new Fixture();
        var purchase = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var term = purchase.Purchase.Subscription;
        f.Billing.Status = "PAID";
        await f.Packages.ReconcileAsync(f.Member.CompanyId, f.Member.MembershipId, term.SubscriptionId, default);
        Assert.Equal(PackageSubscriptionStatus.PAID, term.Status); Assert.Equal(MembershipStatus.ACTIVE, f.Member.Status);
        Assert.Equal(f.Now.AddMonths(1), f.Member.EndsAt);
        Assert.Single(f.Data.OfType<MembershipHistory>(), x => x.EventType == "PACKAGE_PAID");
        await f.Packages.ReconcileAsync(f.Member.CompanyId, f.Member.MembershipId, term.SubscriptionId, default);
        Assert.True((await f.Pay(term, "PAID")).Processed);
        Assert.Equal(f.Now.AddMonths(1), f.Member.EndsAt);
        Assert.Single(f.Data.OfType<MembershipHistory>(), x => x.EventType == "PACKAGE_PAID");
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReconciliationKeepsPaidPurchaseDeferredWhileCompanyOrMembershipSuspended(bool company)
    {
        var f = new Fixture();
        var purchase = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        if (company) f.Company.Status = CompanyStatus.SUSPENDED;
        else f.Member.Status = MembershipStatus.SUSPENDED;
        f.Billing.Status = "PAID";
        for (var i = 0; i < 2; i++)
            await f.Packages.ReconcileAsync(f.Member.CompanyId, f.Member.MembershipId, purchase.Purchase.Subscription.SubscriptionId, default);
        Assert.Equal(PackageSubscriptionStatus.PENDING, purchase.Purchase.Subscription.Status);
        Assert.Null(f.Member.EndsAt);
        Assert.Single(f.Data.OfType<MembershipHistory>(), x => x.EventType == "PACKAGE_PAID_ACTIVATION_DEFERRED");
    }
    [Fact]
    public async Task ReconciliationRejectsInvoiceBindingMismatchAndDoesNotActivateOnDependencyFailure()
    {
        var f = new Fixture();
        var term = (await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default)).Purchase.Subscription;
        f.Billing.Status = "PAID";
        var original = term.BillingInvoiceId; term.BillingInvoiceId = Guid.NewGuid();
        Assert.Equal("BILLING_CORRELATION_CONFLICT", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.ReconcileAsync(f.Member.CompanyId, f.Member.MembershipId, term.SubscriptionId, default))).Code);
        term.BillingInvoiceId = original; f.Billing.Unavailable = true;
        await Assert.ThrowsAsync<BusinessException>(() => f.Packages.ReconcileAsync(f.Member.CompanyId, f.Member.MembershipId, term.SubscriptionId, default));
        Assert.Equal(PackageSubscriptionStatus.PENDING, term.Status); Assert.Null(f.Member.EndsAt);
        Assert.Empty(f.Data.OfType<MembershipHistory>());
    }
    [Theory]
    [InlineData(999)]
    [InlineData(1000.5)]
    [InlineData(50000001)]
    public async Task UnsupportedPayOsAmountDoesNotPersistAPendingPurchase(decimal price)
    {
        var f = new Fixture(); f.Offer.Price = price; f.Package.Price = price;
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default));
        Assert.Equal("PACKAGE_PAYMENT_AMOUNT_UNSUPPORTED", error.Code);
        Assert.Empty(f.Data.OfType<MembershipPackageSubscription>()); Assert.Equal(0, f.Billing.Creates);
    }
    [Fact]
    public async Task PromotionCannotLeaveAnUnpayablePendingPurchase()
    {
        var f = new Fixture();
        await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f), default);
        f.Offer.Price = 1000; f.Package.Price = 1000;
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default));
        Assert.Equal("PACKAGE_PAYMENT_AMOUNT_UNSUPPORTED", error.Code);
        Assert.Empty(f.Data.OfType<MembershipPackageSubscription>()); Assert.Equal(0, f.Billing.Creates);
    }
    [Theory]
    [InlineData(2026, 1, 31, "MONTHLY", 2026, 2, 28)]
    [InlineData(2028, 2, 29, "YEARLY", 2029, 2, 28)]
    public void CalendarTermsHandleMonthEnds(int year, int month, int day, string cycle, int ey, int em, int ed)
        => Assert.Equal(new DateTimeOffset(ey, em, ed, 0, 0, 0, TimeSpan.Zero), PackageTermRules.End(new(year, month, day, 0, 0, 0, TimeSpan.Zero), cycle));

    [Fact]
    public async Task CatalogEditPublishesImmutableOfferAndCycleCannotChange()
    {
        var f = new Fixture();
        var first = await f.Catalog.WritePackageAsync(f.Member.TenantId, null, Input(100000), default);
        var version = f.Data.OfType<MembershipPackageVersion>().Single(x => x.PackageVersionId == first.CurrentVersionId);
        await f.Catalog.WritePackageAsync(f.Member.TenantId, first.PackageId, Input(200000), default);
        Assert.Equal(100000, version.Price); Assert.Equal(2, first.CurrentVersion); Assert.Equal(200000, first.Price);
        var error = await Assert.ThrowsAsync<BusinessException>(() => f.Catalog.WritePackageAsync(f.Member.TenantId, first.PackageId, Input(200000, "YEARLY"), default));
        Assert.Equal("PACKAGE_CYCLE_IMMUTABLE", error.Code);
        Assert.Equal(2, first.CurrentVersion);
    }
    [Fact]
    public async Task FourLimitsCreateImmutableVersionsAndRejectNegativeValues()
    {
        var f=new Fixture();
        var package=await f.Catalog.WritePackageAsync(f.Member.TenantId,null,new(){Code="LIMITED",Name="Limited",Price=100000,BillingCycle="MONTHLY",MaxOpenBusinessNeeds=5,ConnectionRequestsPerMonth=0,MeetingRequestsPerMonth=null,AiQuestionsPerMonth=0},default);
        var old=package.CurrentVersionId;
        Assert.Equal(5,f.Data.OfType<MembershipPackageVersion>().Single(x=>x.PackageVersionId==old).MaxOpenBusinessNeeds);
        await f.Catalog.WritePackageAsync(f.Member.TenantId,package.PackageId,new(){Code="LIMITED",Name="Limited",Price=100000,BillingCycle="MONTHLY",MaxOpenBusinessNeeds=9},default);
        Assert.NotEqual(old,package.CurrentVersionId);
        Assert.Equal(5,f.Data.OfType<MembershipPackageVersion>().Single(x=>x.PackageVersionId==old).MaxOpenBusinessNeeds);
        Assert.Equal(9,package.MaxOpenBusinessNeeds);
        Assert.Equal("INVALID_PACKAGE_ALLOWANCE",(await Assert.ThrowsAsync<BusinessException>(()=>f.Catalog.WritePackageAsync(f.Member.TenantId,null,new(){Code="BAD",Name="Bad",Price=100000,BillingCycle="MONTHLY",ConnectionRequestsPerMonth=-1},default))).Code);
    }
    [Theory]
    [InlineData(999, "PACKAGE_PRICE_OUT_OF_RANGE")]
    [InlineData(50000001, "PACKAGE_PRICE_OUT_OF_RANGE")]
    public async Task PackagePriceMustBeAnAmountPayOsAccepts(decimal price, string code)
    {
        var f = new Fixture();
        Assert.Equal(code, (await Assert.ThrowsAsync<BusinessException>(() => f.Catalog.WritePackageAsync(f.Member.TenantId, null, Input(price), default))).Code);
        await f.Catalog.WritePackageAsync(f.Member.TenantId, null, Input(1000), default);
        await f.Catalog.WritePackageAsync(f.Member.TenantId, null, Input(50000000), default);
    }
    [Fact]
    public async Task PromotionCannotReduceThePayableAmountBelowWhatPayOsAccepts()
    {
        var f = new Fixture();
        Assert.Equal("PROMOTION_PRICE_OUT_OF_RANGE", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f, PromotionDiscountType.AMOUNT, 9500), default))).Code);
        Assert.Equal("PROMOTION_PRICE_OUT_OF_RANGE", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f, PromotionDiscountType.PERCENT, 95), default))).Code);
        // A cap that keeps enough to pay makes the same percentage acceptable.
        await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f, PromotionDiscountType.PERCENT, 95, cap: 9000), default);
    }
    [Fact]
    public async Task VoidAtBillingIsRecordedInTheMembershipHistory()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        f.Billing.Status = "VOID";
        Assert.True((await f.Pay(result.Purchase.Subscription, "VOID")).Processed);
        Assert.True((await f.Pay(result.Purchase.Subscription, "VOID")).Processed);
        Assert.Equal(PackageSubscriptionStatus.VOID, result.Purchase.Subscription.Status); Assert.Null(f.Member.BillingInvoiceId);
        var history = Assert.Single(f.Data.OfType<MembershipHistory>());
        Assert.Equal(("PACKAGE_VOID", "Hóa đơn bị hủy tại hệ thống thanh toán"), (history.EventType, history.Reason));
    }
    [Fact]
    public async Task OverduePurchaseIsCancelledAtBillingOnceAndTheBusinessIsTold()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var term = result.Purchase.Subscription;
        Assert.False(await f.Packages.ExpireOverdueAsync(term.SubscriptionId, default)); // not due yet
        f.Clock.Now = term.DueAt.AddMinutes(1);
        Assert.True(await f.Packages.ExpireOverdueAsync(term.SubscriptionId, default));
        Assert.Equal(PackageSubscriptionStatus.VOID, term.Status); Assert.Equal("VOID", f.Billing.Status); Assert.Null(f.Member.BillingInvoiceId);
        var history = Assert.Single(f.Data.OfType<MembershipHistory>());
        Assert.Equal(("PACKAGE_VOID", "Quá hạn thanh toán", (Guid?)null), (history.EventType, history.Reason, history.ChangedByAccountId));
        var notice = Assert.Single(f.Data.OfType<OutboxMessage>(), x => x.EventType == MembershipNotifications.StatusChanged);
        Assert.Equal("PACKAGE_PURCHASE_VOID", JsonDocument.Parse(notice.Payload).RootElement.GetProperty("action").GetString());
        // Running again changes nothing.
        Assert.False(await f.Packages.ExpireOverdueAsync(term.SubscriptionId, default));
        Assert.Single(f.Data.OfType<MembershipHistory>());
    }
    [Fact]
    public async Task OverduePurchaseWithMoneyAtPayOsIsLeftToThePaymentFlow()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var term = result.Purchase.Subscription; f.Clock.Now = term.DueAt.AddMinutes(1);
        f.Billing.Status = "PAID";
        Assert.False(await f.Packages.ExpireOverdueAsync(term.SubscriptionId, default));
        Assert.Equal(PackageSubscriptionStatus.PENDING, term.Status); Assert.Empty(f.Data.OfType<MembershipHistory>());
        Assert.True((await f.Pay(term, "PAID")).Processed);
        Assert.Equal(MembershipStatus.ACTIVE, f.Member.Status);
    }
    [Fact]
    public async Task OverduePurchaseThatBillingNeverAcceptedEndsLocally()
    {
        var f = new Fixture();
        f.Billing.Unavailable = true;
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var term = result.Purchase.Subscription; f.Clock.Now = term.DueAt.AddMinutes(1);
        Assert.Null(term.BillingInvoiceId);
        // Billing is still unreachable: nothing is decided.
        await Assert.ThrowsAsync<BusinessException>(() => f.Packages.ExpireOverdueAsync(term.SubscriptionId, default));
        Assert.Equal(PackageSubscriptionStatus.PENDING, term.Status);
        f.Billing.Unavailable = false; f.Billing.RejectCreate = true;
        Assert.True(await f.Packages.ExpireOverdueAsync(term.SubscriptionId, default));
        Assert.Equal(PackageSubscriptionStatus.VOID, term.Status); Assert.Equal("Quá hạn thanh toán", Assert.Single(f.Data.OfType<MembershipHistory>()).Reason);
    }
    [Fact]
    public async Task AssociationCancelsOnlyItsOwnMembersPendingPurchase()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var term = result.Purchase.Subscription;
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Packages.AssociationCancelAsync(Guid.NewGuid(), f.Member.MembershipId, term.SubscriptionId, default))).Status);
        f.Billing.Status = "PAID";
        Assert.Equal("PACKAGE_PAYMENT_ALREADY_COLLECTED", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Packages.AssociationCancelAsync(f.Member.TenantId, f.Member.MembershipId, term.SubscriptionId, default))).Code);
        f.Billing.Status = "ISSUED";
        var cancelled = await f.Packages.AssociationCancelAsync(f.Member.TenantId, f.Member.MembershipId, term.SubscriptionId, default);
        Assert.Equal(PackageSubscriptionStatus.VOID, cancelled.Subscription.Status);
        Assert.Equal(PackageVoidReasons.AssociationCancelled, Assert.Single(f.Data.OfType<MembershipHistory>()).Reason);
        Assert.Single(f.Data.OfType<OutboxMessage>(), x => x.EventType == MembershipNotifications.StatusChanged);
    }
    [Fact]
    public async Task LeavingWithAPendingPurchaseRequiresCancellingItFirst()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var leave = f.Leave();
        Assert.Equal("MEMBERSHIP_PAYMENT_IN_PROGRESS", (await Assert.ThrowsAsync<BusinessException>(() =>
            leave.LeaveAsync(f.Member.CompanyId, f.Member.MembershipId, new() { Version = f.Member.Version }, default))).Code);
        f.Billing.Status = "PAID";
        Assert.Equal("PACKAGE_PAYMENT_ALREADY_COLLECTED", (await Assert.ThrowsAsync<BusinessException>(() => leave.LeaveAsync(f.Member.CompanyId,
            f.Member.MembershipId, new() { Version = f.Member.Version, CancelPendingPurchase = true }, default))).Code);
        Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status);
        f.Billing.Status = "ISSUED";
        var left = await leave.LeaveAsync(f.Member.CompanyId, f.Member.MembershipId,
            new() { Version = f.Member.Version, CancelPendingPurchase = true }, default);
        Assert.Equal(MembershipStatus.CANCELLED, left.Status); Assert.Equal(PackageSubscriptionStatus.VOID, result.Purchase.Subscription.Status);
        Assert.Equal(["PACKAGE_VOID", "LEFT"], f.Data.OfType<MembershipHistory>().Select(x => x.EventType));
    }
    [Fact]
    public async Task PaymentWhileTheAssociationSuspendedTheMemberStartsWhenItRestoresThem()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        f.Member.Status = MembershipStatus.SUSPENDED;
        f.Billing.Status = "PAID";
        Assert.True((await f.Pay(result.Purchase.Subscription, "PAID")).Processed);
        Assert.Equal(PackageSubscriptionStatus.PENDING, result.Purchase.Subscription.Status);
        var deferred = Assert.Single(f.Data.OfType<MembershipHistory>());
        Assert.Equal(("PACKAGE_PAID_ACTIVATION_DEFERRED", "MEMBERSHIP_SUSPENDED"), (deferred.EventType, deferred.Reason));
        // The paid term does not block the restore, it starts with it.
        await f.Lifecycle.RestoreAsync(f.Member.TenantId, f.Member.MembershipId, new() { Version = f.Member.Version }, default);
        Assert.Equal(PackageSubscriptionStatus.PAID, result.Purchase.Subscription.Status);
        Assert.Equal(MembershipStatus.ACTIVE, f.Member.Status); Assert.Equal(f.Now.AddMonths(1), f.Member.EndsAt);
        Assert.Contains(f.Data.OfType<MembershipHistory>(), x => x.EventType == "PACKAGE_PAID" && x.Reason == "DEFERRED_BILLING_PAID");
    }
    [Fact]
    public async Task AnUnpaidPurchaseStillBlocksRestoringAMember()
    {
        var f = new Fixture();
        await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        f.Member.Status = MembershipStatus.SUSPENDED;
        Assert.Equal("MEMBERSHIP_PAYMENT_IN_PROGRESS", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Lifecycle.RestoreAsync(f.Member.TenantId, f.Member.MembershipId, new() { Version = f.Member.Version }, default))).Code);
    }
    [Theory]
    [InlineData(0, "MONTHLY", "INVALID_PACKAGE_PRICE")]
    [InlineData(-1, "MONTHLY", "INVALID_PACKAGE_PRICE")]
    [InlineData(100, "ONE_TIME", "INVALID_PACKAGE_CYCLE")]
    public async Task InvalidOffersCannotBeSaved(decimal price, string cycle, string code)
    {
        var f = new Fixture();
        Assert.Equal(code, (await Assert.ThrowsAsync<BusinessException>(() => f.Catalog.WritePackageAsync(f.Member.TenantId, null, Input(price, cycle), default))).Code);
    }
    [Fact]
    public async Task PurchaseIsIdempotentAndOnePendingInvoiceUsesOfferPrice()
    {
        var f = new Fixture(); var request = f.Request();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, request, default);
        var again = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, request, default);
        Assert.Equal(result.Purchase.Subscription.SubscriptionId, again.Purchase.Subscription.SubscriptionId);
        Assert.Equal(1, f.Billing.Creates); Assert.Equal(f.Offer.Price, f.Billing.Last!.Amount);
        Assert.Equal(f.Offer.PackageVersionId, f.Billing.Last.PackageVersionId);
        Assert.Equal(PackageSubscriptionStatus.PENDING, result.Purchase.Subscription.Status); Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status);
        Assert.Equal("PENDING_PACKAGE_PURCHASE_EXISTS", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
    }
    [Fact]
    public async Task DisabledOrForeignOfferCannotBePurchased()
    {
        var f = new Fixture(); f.Package.Status = ActiveStatus.INACTIVE;
        Assert.Equal("PACKAGE_OFFER_NOT_AVAILABLE", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
        f.Package.Status = ActiveStatus.ACTIVE; f.Package.TenantId = Guid.NewGuid();
        Assert.Equal("PACKAGE_NOT_FOUND", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
    }
    [Fact]
    public async Task OwnerIsolationAndExistingLegacyInvoiceArePreserved()
    {
        var f = new Fixture();
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.HistoryAsync(Guid.NewGuid(), f.Member.MembershipId, default))).Status);
        f.Member.BillingInvoiceId = Guid.NewGuid();
        Assert.Equal("EXISTING_MEMBERSHIP_INVOICE_REQUIRES_PAYMENT", (await Assert.ThrowsAsync<BusinessException>(() => f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
    }
    [Fact]
    public async Task FailedProvisioningRetainsPendingPurchaseForRetry()
    {
        var f = new Fixture(); f.Billing.Unavailable = true;
        var request = f.Request();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, request, default);
        Assert.Equal("BILLING_UNAVAILABLE", result.InvoiceProvisioningStatus);
        Assert.Null(result.Purchase.Subscription.BillingInvoiceId); Assert.Single(f.Data.OfType<MembershipPackageSubscription>());
        f.Billing.Unavailable = false;
        var retry = await f.Packages.RetryAsync(f.Member.CompanyId, f.Member.MembershipId, result.Purchase.Subscription.SubscriptionId, default);
        Assert.Equal("PROVISIONED", retry.InvoiceProvisioningStatus); Assert.Single(f.Data.OfType<MembershipPackageSubscription>());
    }
    [Fact]
    public async Task PaidTermSurvivesCatalogChangesAndDuplicateDeliveryDoesNotExtend()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        f.Package.Status = ActiveStatus.INACTIVE; f.Billing.Status = "PAID";
        Assert.True((await f.Pay(result.Purchase.Subscription, "PAID")).Processed);
        Assert.Equal(MembershipStatus.ACTIVE, f.Member.Status); var end = f.Member.EndsAt;
        Assert.Equal(f.Now.AddMonths(1), end);
        Assert.True((await f.Pay(result.Purchase.Subscription, "PAID")).Processed);
        Assert.Equal(end, f.Member.EndsAt); Assert.Single(f.Data.OfType<MembershipHistory>());
        await f.Catalog.WritePackageAsync(f.Member.TenantId, f.Package.PackageId, Input(9999), default);
        var history = await f.Packages.HistoryAsync(f.Member.CompanyId, f.Member.MembershipId, default);
        Assert.Equal(10000, history.Single().PackageVersion.Price); Assert.Equal("Original description", history.Single().PackageVersion.Description);
    }
    [Fact]
    public async Task PaymentDuringSuspensionIsKeptAndStartsOnlyWhenTheCompanyIsRestored()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var company = f.Company; var admin = new PlatformAdmin(); var companies = f.Suspension(admin);
        await companies.SuspendAsync(company.CompanyId, Status(company, "Hồ sơ sai sự thật"), default);
        Assert.Equal(CompanyStatus.SUSPENDED, company.Status);
        Assert.Equal("Hồ sơ sai sự thật", company.StatusReason); Assert.Equal(admin.AccountId, company.StatusChangedByAccountId);

        // A payment started before the suspension succeeds afterwards: the money is recorded, nothing starts.
        f.Billing.Status = "PAID";
        Assert.True((await f.Pay(result.Purchase.Subscription, "PAID")).Processed);
        Assert.True((await f.Pay(result.Purchase.Subscription, "PAID")).Processed);
        Assert.Equal(PackageSubscriptionStatus.PENDING, result.Purchase.Subscription.Status);
        Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status);
        Assert.Equal("PACKAGE_PAID_ACTIVATION_DEFERRED", Assert.Single(f.Data.OfType<MembershipHistory>()).EventType);
        // New purchases and renewals are refused while suspended.
        Assert.Equal("COMPANY_NOT_ACTIVE", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);

        await companies.RestoreAsync(company.CompanyId, Status(company, "Đã bổ sung hồ sơ hợp lệ"), default);
        Assert.Equal(CompanyStatus.ACTIVE, company.Status); Assert.Equal("Đã bổ sung hồ sơ hợp lệ", company.StatusReason);
        // Owners are told about both platform decisions, with the reason.
        Assert.Equal(["SUSPENDED", "ACTIVE"], f.Data.OfType<OutboxMessage>().Where(x => x.EventType == MembershipNotifications.CompanyStatusChanged)
            .Select(x => System.Text.Json.JsonDocument.Parse(x.Payload).RootElement.GetProperty("status").GetString()));
        Assert.Equal(PackageSubscriptionStatus.PAID, result.Purchase.Subscription.Status);
        Assert.Equal(MembershipStatus.ACTIVE, f.Member.Status); Assert.Equal(f.Now.AddMonths(1), f.Member.EndsAt);
        Assert.Contains(f.Data.OfType<MembershipHistory>(), x => x.EventType == "PACKAGE_PAID" && x.Reason == "DEFERRED_BILLING_PAID");
    }
    [Fact]
    public async Task RestoringACompanyNeverRestoresAMembershipTheAssociationSuspended()
    {
        var f = new Fixture();
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var company = f.Company; var companies = f.Suspension(new PlatformAdmin());
        await companies.SuspendAsync(company.CompanyId, Status(company, "Vi phạm quy định"), default);
        f.Billing.Status = "PAID"; await f.Pay(result.Purchase.Subscription, "PAID");
        f.Member.Status = MembershipStatus.SUSPENDED;
        await companies.RestoreAsync(company.CompanyId, Status(company, "Đã khắc phục"), default);
        Assert.Equal(CompanyStatus.ACTIVE, company.Status);
        Assert.Equal(MembershipStatus.SUSPENDED, f.Member.Status); Assert.Equal(PackageSubscriptionStatus.PENDING, result.Purchase.Subscription.Status);
    }
    [Fact]
    public async Task SuspensionRequiresAReasonTheCurrentVersionAndAnActiveCompany()
    {
        var f = new Fixture(); var company = f.Company; var companies = f.Suspension(new PlatformAdmin());
        Assert.Equal("COMPANY_STATUS_REASON_REQUIRED", (await Assert.ThrowsAsync<BusinessException>(() =>
            companies.SuspendAsync(company.CompanyId, Status(company, "  "), default))).Code);
        Assert.Equal(409, (await Assert.ThrowsAsync<BusinessException>(() =>
            companies.SuspendAsync(company.CompanyId, new() { Reason = "Vi phạm", Version = company.Version + 1 }, default))).Status);
        Assert.Equal("INVALID_COMPANY_TRANSITION", (await Assert.ThrowsAsync<BusinessException>(() =>
            companies.RestoreAsync(company.CompanyId, Status(company, "Không bị đình chỉ"), default))).Code);
        // Suspending no longer mutates Billing; new payment attempts read this committed status.
        f.Billing.Unavailable = true;
        await companies.SuspendAsync(company.CompanyId, Status(company, "Vi phạm"), default);
        Assert.Equal(CompanyStatus.SUSPENDED, company.Status);
    }
    [Fact]
    public async Task OwnerListsOnlyTheirOwnApplicationsNewestFirst()
    {
        var f = new Fixture(); var company = f.Member.CompanyId;
        MembershipApplication Application(Guid owner, int day) => new() { ApplicationId = Guid.NewGuid(), CompanyId = owner, TenantId = Guid.NewGuid(),
            Status = MembershipApplicationStatus.SUBMITTED, CreatedAt = f.Now.AddDays(day) };
        var older = Application(company, -2); var newer = Application(company, -1);
        f.Data.AddRange([older, newer, Application(Guid.NewGuid(), 0)]);
        var service = new MembershipApplicationService(f.Store, new Actor(company, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        var page = await service.ListOwnedAsync(company, null, 1, 20, default);
        Assert.Equal([newer.ApplicationId, older.ApplicationId], page.Items.Select(x => x.ApplicationId));
        Assert.Equal(2, page.Total);
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.ListOwnedAsync(Guid.NewGuid(), null, 1, 20, default))).Status);
    }
    private static CompanyStatusInput Status(Company company, string reason) => new() { Reason = reason, Version = company.Version };
    [Fact]
    public async Task RenewalHasSeparateInvoiceAndStartsAfterExistingTerm()
    {
        var f = new Fixture(); f.Member.Status = MembershipStatus.ACTIVE; f.Member.PackageId = f.Package.PackageId;
        var oldInvoice = Guid.NewGuid(); var oldEnd = f.Now.AddDays(10); f.Member.BillingInvoiceId = oldInvoice; f.Member.EndsAt = oldEnd;
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.Equal(oldInvoice, f.Member.BillingInvoiceId); Assert.Equal(oldEnd, f.Member.EndsAt);
        Assert.NotEqual(oldInvoice, result.Purchase.Subscription.BillingInvoiceId);
        f.Billing.Status = "PAID"; await f.Pay(result.Purchase.Subscription, "PAID");
        Assert.Equal(oldEnd, result.Purchase.Subscription.StartsAt); Assert.Equal(oldEnd.AddMonths(1), f.Member.EndsAt);
    }
    [Fact]
    public async Task PaidApplicationSourceWithoutPackageSubscriptionCannotActivate()
    {
        var f = new Fixture(); var application = Guid.NewGuid(); var invoice = Guid.NewGuid();
        f.Member.SourceId = application; f.Member.BillingInvoiceId = invoice;
        f.Data.Add(new MembershipApplication { ApplicationId = application, TenantId = f.Member.TenantId,
            CompanyId = f.Member.CompanyId, Status = MembershipApplicationStatus.APPROVED });
        f.Billing.Status = "PAID";
        var result = await f.Pay(new MembershipPackageSubscription { SubscriptionId = application,
            MembershipId = f.Member.MembershipId, BillingInvoiceId = invoice }, "PAID");
        Assert.False(result.Processed); Assert.Equal("BILLING_EVENT_CORRELATION_MISMATCH", result.ErrorCode);
        Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status); Assert.Null(f.Member.EndsAt);
        Assert.Empty(f.Data.OfType<MembershipHistory>());
    }
    [Fact]
    public async Task NonPaidOrWrongInvoiceCannotActivate()
    {
        var f = new Fixture(); var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.True((await f.Pay(result.Purchase.Subscription, "ISSUED")).Processed);
        Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status);
        f.Billing.Status = "PAID";
        var wrong = await f.Pay(result.Purchase.Subscription, "PAID", Guid.NewGuid());
        Assert.False(wrong.Processed); Assert.Equal("BILLING_EVENT_CORRELATION_MISMATCH", wrong.ErrorCode);
        Assert.Equal(MembershipStatus.PENDING_FEE, f.Member.Status);
    }
    private static PackageInput Input(decimal price, string cycle = "MONTHLY") => new() { Code = "PACKAGE", Name = "Member package", Price = price, BillingCycle = cycle };
    [Fact]
    public async Task ActiveCompanyWithoutSaApprovedRegistrationCannotJoin()
    {
        var f = new Fixture(); f.Data.RemoveAll(x => x is BusinessRegistration);
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        Assert.Equal("BUSINESS_REGISTRATION_NOT_APPROVED", (await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(f.Member.CompanyId, new() { TenantId = f.Member.TenantId }, default))).Code);
    }
    [Fact]
    public async Task SaApprovedDossierAllowsJoiningWithoutAnotherDossier()
    {
        var f = new Fixture(); f.Data.Remove(f.Member);
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.SUBMITTED };
        f.Data.Add(app);
        var service = new MembershipApprovalService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new(f.Store, new Quota()));
        var result = await service.ApproveAsync(app.TenantId, app.ApplicationId, new() { Version = app.Version }, default);
        Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status); Assert.Null(result.Membership.BillingInvoiceId);
        Assert.Equal(0, f.Billing.Creates);
    }
    [Fact]
    public async Task ApprovedBusinessDocumentViewHasNoStorageKeysAndTenantCannotReadDraftOrOtherDocument()
    {
        var f = new Fixture(); var registration = f.Data.OfType<BusinessRegistration>().Single();
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.SUBMITTED };
        f.Data.Add(app);
        f.Data.Add(new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid(), Code = "BUSINESS_REGISTRATION_CERTIFICATE", Name = "Giấy chứng nhận đăng ký doanh nghiệp", IsRequired = true, Status = ActiveStatus.ACTIVE });
        f.Data.Add(new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = registration.RegistrationId, DocumentType = "BUSINESS_REGISTRATION_CERTIFICATE", FileName = "certificate.pdf", ObjectKey = "private-storage-key", ChecksumSha256 = "private-checksum" });
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        var view = await service.ReviewAsync(app.TenantId, app.ApplicationId, default);
        Assert.Single(view.ApprovedBusinessRegistration!.Documents);
        Assert.DoesNotContain("private-", JsonSerializer.Serialize(view.ApprovedBusinessRegistration));
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.ReviewAsync(Guid.NewGuid(), app.ApplicationId, default))).Status);
        Assert.Equal(404, (await Assert.ThrowsAsync<BusinessException>(() => service.DownloadApprovedBusinessAsync(app.ApplicationId, Guid.NewGuid(), app.TenantId, default))).Status);
        app.Status = MembershipApplicationStatus.DRAFT;
        Assert.Null((await service.ReviewAsync(app.TenantId, app.ApplicationId, default)).ApprovedBusinessRegistration);
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.DownloadApprovedBusinessAsync(app.ApplicationId, f.Data.OfType<BusinessRegistrationDocument>().Single().DocumentId, app.TenantId, default))).Status);
    }
    [Fact]
    public async Task JoiningDownloadReadsTheApprovedRegistrationFileWithoutCopyingAnotherDossier()
    {
        var f = new Fixture(); var registration = f.Data.OfType<BusinessRegistration>().Single();
        var document = new BusinessRegistrationDocument { DocumentId = Guid.NewGuid(), RegistrationId = registration.RegistrationId,
            DocumentType = "BUSINESS_REGISTRATION_CERTIFICATE", FileName = "certificate.pdf", ObjectKey = "approved-original", ChecksumSha256 = "verified-original" };
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.SUBMITTED };
        f.Data.AddRange([document, app]);
        var storage = new ApprovedDocumentStorage(registration.RegistrationId, document);
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), storage);
        var ownerDownload = await service.DownloadApprovedBusinessAsync(app.ApplicationId, document.DocumentId, null, default);
        var associationDownload = await service.DownloadApprovedBusinessAsync(app.ApplicationId, document.DocumentId, app.TenantId, default);
        Assert.Equal(ownerDownload.Bytes, associationDownload.Bytes); Assert.Equal("certificate.pdf", associationDownload.FileName);
        Assert.Equal(2, storage.Reads);
    }
    [Fact]
    public async Task EligibilityApprovalDoesNotSelectPackageOrCallBilling()
    {
        var f = new Fixture(); f.Data.Remove(f.Member); f.Package.Status = ActiveStatus.INACTIVE; f.Billing.Unavailable = true;
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.SUBMITTED };
        f.Data.Add(app);
        var service = new MembershipApprovalService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new(f.Store, new Quota()));
        var result = await service.ApproveAsync(app.TenantId, app.ApplicationId, new() { Version = app.Version }, default);
        Assert.Equal("AWAITING_PACKAGE_SELECTION", result.InvoiceProvisioningStatus);
        Assert.Null(result.Membership.PackageId); Assert.Null(result.Membership.BillingInvoiceId); Assert.Null(result.Membership.EndsAt);
        Assert.Equal(MembershipStatus.PENDING_FEE, result.Membership.Status);
        Assert.Equal(0, f.Billing.Creates); Assert.Empty(f.Data.OfType<MembershipPackageSubscription>());
    }
    [Fact]
    public async Task DraftCanSubmitEvenWhenPackageCatalogIsInactive()
    {
        var f = new Fixture(); f.Data.Remove(f.Member); f.Package.Status = ActiveStatus.INACTIVE;
        var app = new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = MembershipApplicationStatus.DRAFT };
        f.Data.Add(app);
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        var result = await service.SubmitAsync(app.ApplicationId, new() { Version = app.Version }, default);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, result.Application.Status);
        Assert.Empty(f.Data.OfType<MembershipPackageSubscription>()); Assert.Equal(0, f.Billing.Creates);
    }
    [Fact]
    public async Task DifferentPackageCanBePaidAheadButOnlySwitchesAtItsScheduledStart()
    {
        var f = new Fixture(); f.Member.Status = MembershipStatus.ACTIVE; f.Member.PackageId = Guid.NewGuid(); f.Member.EndsAt = f.Now.AddDays(10);
        var currentPackage = f.Member.PackageId; var end = f.Member.EndsAt!.Value; var invoice = Guid.NewGuid(); f.Member.BillingInvoiceId = invoice;
        var purchase = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        f.Billing.Status = "PAID";
        Assert.True((await f.Pay(purchase.Purchase.Subscription, "PAID")).Processed);
        var term = purchase.Purchase.Subscription;
        Assert.Equal(end, term.StartsAt); Assert.Equal(end.AddMonths(1), term.EndsAt);
        Assert.Equal(currentPackage, f.Member.PackageId); Assert.Equal(invoice, f.Member.BillingInvoiceId);
        Assert.Equal(term.EndsAt, f.Member.EndsAt); // Continuous paid coverage, with current benefits preserved.
        var handler = new BillingInvoiceStatusHandler(f.Store, f.Clock, f.Billing);
        Assert.False(await handler.AdvanceScheduledAsync(f.Member.MembershipId, f.Member.TenantId, default));
        Assert.Equal("SCHEDULED_PACKAGE_PURCHASE_EXISTS", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default))).Code);
        f.Clock.Now = end;
        Assert.True(await handler.AdvanceScheduledAsync(f.Member.MembershipId, f.Member.TenantId, default));
        Assert.Equal(f.Package.PackageId, f.Member.PackageId); Assert.Equal(term.BillingInvoiceId, f.Member.BillingInvoiceId);
        Assert.False(await handler.AdvanceScheduledAsync(f.Member.MembershipId, f.Member.TenantId, default));
        Assert.Equal(end.AddMonths(1), f.Member.EndsAt);
        Assert.Single(f.Data.OfType<MembershipHistory>(), x => x.EventType == "PACKAGE_TERM_STARTED");
    }
    [Fact]
    public async Task InvoiceDueDateUsesPersistedPostgresPrecision()
    {
        var f = new Fixture(new DateTimeOffset(2026, 10, 13, 0, 0, 0, TimeSpan.Zero).AddTicks(17));
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.Equal(0, result.Purchase.Subscription.DueAt.UtcTicks % TimeSpan.TicksPerMicrosecond);
        Assert.Equal(result.Purchase.Subscription.DueAt, f.Billing.Last!.DueAt);
    }
    private static PromotionInput Promotion(Fixture f, PromotionDiscountType type = PromotionDiscountType.PERCENT, decimal value = 20,
        bool newPurchase = true, bool renewal = true, int? limit = null, DateTimeOffset? starts = null, decimal? cap = null) => new()
    {
        PackageId = f.Package.PackageId, Name = "Khuyến mãi tháng 11", DiscountType = type, DiscountValue = value, MaxDiscountAmount = cap,
        AppliesToNewPurchase = newPurchase, AppliesToRenewal = renewal, StartsAt = starts, EndsAt = f.Now.AddDays(10), RedemptionLimit = limit
    };

    [Theory]
    [InlineData("PERCENT", 20, null, 1_000_000, 200_000)]
    [InlineData("PERCENT", 12.5, null, 99_999, 12_500)]
    [InlineData("PERCENT", 50, 300_000d, 1_000_000, 300_000)]
    [InlineData("AMOUNT", 150_000, null, 1_000_000, 150_000)]
    [InlineData("AMOUNT", 150_000, null, 150_000, 0)]
    public void Discount_is_rounded_capped_and_never_the_whole_price(string type, decimal value, double? cap, decimal price, decimal expected)
    {
        var promotion = new MembershipPackagePromotion { DiscountType = Enum.Parse<PromotionDiscountType>(type), DiscountValue = value,
            MaxDiscountAmount = cap is null ? null : (decimal)cap.Value };
        Assert.Equal(expected, PromotionRules.Discount(promotion, price));
    }

    [Fact]
    public async Task Purchase_takes_the_running_promotion_and_bills_the_reduced_amount()
    {
        var f = new Fixture();
        var created = await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f), default);
        Assert.Equal("RUNNING", created.State);
        var listed = (await f.Catalog.GetPackageAsync(f.Member.TenantId, f.Package.PackageId, default)).Promotion!;
        Assert.Equal((20m, (decimal?)2000m, (decimal?)2000m), (listed.DiscountValue, listed.NewPurchaseDiscount, listed.RenewalDiscount));
        var result = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        var term = result.Purchase.Subscription;
        Assert.Equal((PackagePurchaseKind.NEW_PURCHASE, (Guid?)created.Promotion.PromotionId, "Khuyến mãi tháng 11", 2000m),
            (term.PurchaseKind, term.PromotionId, term.PromotionName, term.DiscountAmount));
        Assert.Equal((10000m, 2000m, "Khuyến mãi tháng 11", (Guid?)created.Promotion.PromotionId),
            (f.Billing.Last!.Amount, f.Billing.Last.DiscountAmount, f.Billing.Last.DiscountDescription, f.Billing.Last.PromotionId));
        Assert.Equal(1, (await f.Promotions.ListAsync(f.Member.TenantId, null, default)).Single().Redemptions);
    }

    [Fact]
    public async Task Renewal_only_promotion_skips_a_first_purchase_and_applies_to_the_same_package_again()
    {
        var f = new Fixture();
        await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f, newPurchase: false), default);
        var first = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.Equal((PackagePurchaseKind.NEW_PURCHASE, 0m, (decimal?)null), (first.Purchase.Subscription.PurchaseKind,
            first.Purchase.Subscription.DiscountAmount, f.Billing.Last!.DiscountAmount));
        first.Purchase.Subscription.Status = PackageSubscriptionStatus.VOID;
        f.Member.Status = MembershipStatus.EXPIRED; f.Member.PackageId = f.Package.PackageId; f.Member.EndsAt = f.Now.AddDays(-1);
        var renewal = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.Equal((PackagePurchaseKind.RENEWAL, 2000m), (renewal.Purchase.Subscription.PurchaseKind, renewal.Purchase.Subscription.DiscountAmount));
    }

    [Fact]
    public async Task Redemption_limit_counts_unpaid_and_paid_purchases_but_not_void_ones()
    {
        var f = new Fixture();
        var promotion = (await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f, limit: 1), default)).Promotion;
        var taken = new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = Guid.NewGuid(), Status = PackageSubscriptionStatus.PAID,
            PromotionId = promotion.PromotionId, PromotionName = promotion.Name, DiscountAmount = 20 };
        f.Data.Add(taken);
        Assert.Null(await f.Promotions.ApplicableAsync(f.Member.TenantId, f.Package.PackageId, PackagePurchaseKind.NEW_PURCHASE, f.Now, default));
        Assert.Equal("FULL", (await f.Promotions.ListAsync(f.Member.TenantId, null, default)).Single().State);
        Assert.Null((await f.Catalog.GetPackageAsync(f.Member.TenantId, f.Package.PackageId, default)).Promotion);
        taken.Status = PackageSubscriptionStatus.VOID;
        Assert.NotNull(await f.Promotions.ApplicableAsync(f.Member.TenantId, f.Package.PackageId, PackagePurchaseKind.NEW_PURCHASE, f.Now, default));
    }

    [Fact]
    public async Task Promotion_terms_are_validated_and_one_package_runs_one_promotion_at_a_time()
    {
        var f = new Fixture();
        async Task<string> Fails(PromotionInput input) =>
            (await Assert.ThrowsAsync<BusinessException>(() => f.Promotions.CreateAsync(f.Member.TenantId, input, default))).Code;
        Assert.Equal("INVALID_PROMOTION_DISCOUNT", await Fails(Promotion(f, value: 100)));
        Assert.Equal("INVALID_PROMOTION_DISCOUNT", await Fails(Promotion(f, PromotionDiscountType.AMOUNT, 10, cap: 5)));
        Assert.Equal("PROMOTION_DISCOUNT_EXCEEDS_PRICE", await Fails(Promotion(f, PromotionDiscountType.AMOUNT, 10000)));
        Assert.Equal("PROMOTION_PURCHASE_KIND_REQUIRED", await Fails(Promotion(f, newPurchase: false, renewal: false)));
        Assert.Equal("INVALID_PROMOTION_LIMIT", await Fails(Promotion(f, limit: 0)));
        await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f), default);
        Assert.Equal("PROMOTION_PERIOD_OVERLAP", await Fails(Promotion(f, starts: f.Now.AddDays(5))));
    }

    [Fact]
    public async Task Package_price_cannot_drop_to_a_fixed_amount_promotion()
    {
        var f = new Fixture();
        await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f, PromotionDiscountType.AMOUNT, 5000), default);
        Assert.Equal("PROMOTION_DISCOUNT_EXCEEDS_PRICE", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Catalog.WritePackageAsync(f.Member.TenantId, f.Package.PackageId, Input(5000), default))).Code);
        // Something is left to pay, but less than PayOS accepts.
        Assert.Equal("PROMOTION_PRICE_OUT_OF_RANGE", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Catalog.WritePackageAsync(f.Member.TenantId, f.Package.PackageId, Input(5500), default))).Code);
        await f.Catalog.WritePackageAsync(f.Member.TenantId, f.Package.PackageId, Input(8000), default);
    }

    [Fact]
    public async Task Started_promotion_keeps_its_terms_and_an_early_end_stops_new_discounts_only()
    {
        var f = new Fixture();
        var running = (await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f), default)).Promotion;
        var changed = Promotion(f, value: 30);
        Assert.Equal("PROMOTION_TERMS_LOCKED", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Promotions.UpdateAsync(f.Member.TenantId, running.PromotionId, changed, default))).Code);
        var extended = Promotion(f, limit: 5);
        extended = new PromotionInput { PackageId = extended.PackageId, Name = "Đổi tên", DiscountType = extended.DiscountType,
            DiscountValue = extended.DiscountValue, AppliesToNewPurchase = true, AppliesToRenewal = true, EndsAt = f.Now.AddDays(20), RedemptionLimit = 5 };
        var updated = await f.Promotions.UpdateAsync(f.Member.TenantId, running.PromotionId, extended, default);
        Assert.Equal(("Đổi tên", f.Now.AddDays(20), (int?)5), (updated.Promotion.Name, updated.Promotion.EndsAt, updated.Promotion.RedemptionLimit));
        Assert.Equal("PROMOTION_ALREADY_STARTED", (await Assert.ThrowsAsync<BusinessException>(() =>
            f.Promotions.DeleteAsync(f.Member.TenantId, running.PromotionId, default))).Code);
        Assert.Equal("ENDED", (await f.Promotions.EndAsync(f.Member.TenantId, running.PromotionId, default)).State);
        var purchase = await f.Packages.PurchaseAsync(f.Member.CompanyId, f.Member.MembershipId, f.Request(), default);
        Assert.Equal((0m, (Guid?)null), (purchase.Purchase.Subscription.DiscountAmount, purchase.Purchase.Subscription.PromotionId));
        var later = new PromotionInput { PackageId = f.Package.PackageId, Name = "Sắp tới", DiscountType = PromotionDiscountType.PERCENT,
            DiscountValue = 10, AppliesToNewPurchase = true, StartsAt = f.Now.AddDays(21), EndsAt = f.Now.AddDays(30) };
        var scheduled = (await f.Promotions.CreateAsync(f.Member.TenantId, later, default)).Promotion;
        Assert.Equal("SCHEDULED", (await f.Promotions.ListAsync(f.Member.TenantId, f.Package.PackageId, default)).First().State);
        Assert.True(await f.Promotions.DeleteAsync(f.Member.TenantId, scheduled.PromotionId, default));
        Assert.DoesNotContain(f.Data.OfType<MembershipPackagePromotion>(), x => x.PromotionId == scheduled.PromotionId);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Public_listing_uses_the_same_reduction_and_purchase_conditions(bool newPurchase, bool renewal)
    {
        var f = new Fixture();
        await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f, newPurchase: newPurchase, renewal: renewal, limit: 5), default);
        await f.Promotions.HydrateAsync([f.Package], default);
        var offer = Assert.IsType<PackagePromotionOffer>(f.Package.Promotion);
        Assert.Equal(newPurchase ? 2000m : (decimal?)null, offer.NewPurchaseDiscount);
        Assert.Equal(renewal ? 2000m : (decimal?)null, offer.RenewalDiscount);
        Assert.Equal(5, offer.RemainingRedemptions);
        Assert.Equal(f.Now.AddDays(10), offer.EndsAt);
        Assert.Equal(10000m, f.Package.Price);
    }

    [Theory]
    [InlineData("scheduled")]
    [InlineData("expired")]
    [InlineData("ended")]
    [InlineData("full")]
    public async Task Public_listing_does_not_advertise_unavailable_promotions(string state)
    {
        var f = new Fixture();
        var promotion = (await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f, limit: 1), default)).Promotion;
        await f.Promotions.HydrateAsync([f.Package], default);
        Assert.NotNull(f.Package.Promotion);
        if (state == "scheduled") promotion.StartsAt = f.Now.AddDays(1);
        if (state == "expired") promotion.EndsAt = f.Now;
        if (state == "ended") promotion.EndedAt = f.Now;
        if (state == "full") f.Data.Add(new MembershipPackageSubscription { PromotionId = promotion.PromotionId, Status = PackageSubscriptionStatus.PENDING });
        await f.Promotions.HydrateAsync([f.Package], default);
        Assert.Null(f.Package.Promotion);
        Assert.Equal(10000m, f.Package.Price);
    }

    [Theory]
    [InlineData("PERCENT", 50, 15, 15)]
    [InlineData("AMOUNT", 30, null, 30)]
    public async Task Public_listing_respects_percentage_caps_and_fixed_amounts(string type, decimal value, int? cap, decimal expected)
    {
        var f = new Fixture();
        await f.Promotions.CreateAsync(f.Member.TenantId, Promotion(f, Enum.Parse<PromotionDiscountType>(type), value, cap: cap), default);
        await f.Promotions.HydrateAsync([f.Package], default);
        Assert.Equal(expected, f.Package.Promotion!.NewPurchaseDiscount);
        Assert.Equal(expected, f.Package.Promotion.RenewalDiscount);
    }

    [Fact]
    public async Task InvitationAcceptanceSubmitsApprovedDossierWithoutCreatingMembershipOrInvoice()
    {
        var f = new Fixture(); f.Data.Remove(f.Member);
        var actor = new Actor(f.Member.CompanyId, f.Member.TenantId);
        var applications = new MembershipApplicationService(f.Store, actor, new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        var service = new MembershipInvitationService(f.Store, actor, new FixedClock(f.Now), applications, null!, null!);
        var invite = new MembershipInvitation { InvitationId = Guid.NewGuid(), TenantId = f.Member.TenantId, CompanyId = f.Member.CompanyId, Status = MembershipInvitationStatus.PENDING };
        f.Data.Add(invite);
        var result = await service.AcceptAsync(invite.CompanyId, invite.InvitationId, default);
        Assert.Equal(MembershipInvitationStatus.ACCEPTED, result.Invitation.Invitation.Status);
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, result.Application.Application.Status);
        Assert.Equal(f.Now, result.Application.Application.SubmittedAt);
        Assert.Equal(invite.InvitationId, result.Application.Application.InvitationId);
        Assert.Empty(f.Data.OfType<Membership>()); Assert.Equal(0, f.Billing.Creates);
        Assert.Equal("INVALID_INVITATION_TRANSITION", (await Assert.ThrowsAsync<BusinessException>(() => service.AcceptAsync(invite.CompanyId, invite.InvitationId, default))).Code);
    }
    [Theory]
    [InlineData(MembershipApplicationStatus.DRAFT)]
    [InlineData(MembershipApplicationStatus.SUBMITTED)]
    public async Task OpenJoinRequestPreventsAnotherDraftButAnotherAssociationIsIndependent(MembershipApplicationStatus status)
    {
        var f = new Fixture(); f.Data.Remove(f.Member);
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        f.Data.Add(new MembershipApplication { ApplicationId = Guid.NewGuid(), CompanyId = f.Member.CompanyId, TenantId = f.Member.TenantId, Status = status });
        Assert.Equal("MEMBERSHIP_APPLICATION_ALREADY_EXISTS", (await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(f.Member.CompanyId, new() { TenantId = f.Member.TenantId }, default))).Code);
        var different = await service.CreateAsync(f.Member.CompanyId, new() { TenantId = Guid.NewGuid() }, default);
        Assert.Equal(MembershipApplicationStatus.DRAFT, different.Application.Status);
    }
    [Theory]
    [InlineData(MembershipStatus.ACTIVE)]
    [InlineData(MembershipStatus.PENDING_FEE)]
    [InlineData(MembershipStatus.SUSPENDED)]
    [InlineData(MembershipStatus.EXPIRED)]
    public async Task ExistingMembershipPreventsNewApplication(MembershipStatus status)
    {
        var f = new Fixture(); f.Member.Status = status;
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        Assert.Equal("MEMBERSHIP_ALREADY_EXISTS", (await Assert.ThrowsAsync<BusinessException>(() => service.CreateAsync(f.Member.CompanyId, new() { TenantId = f.Member.TenantId }, default))).Code);
    }
    [Fact]
    public async Task RelationshipSummaryIsOwnerOnlyAndKeepsOtherCompaniesOut()
    {
        var f = new Fixture();
        var service = new MembershipApplicationService(f.Store, new Actor(f.Member.CompanyId, f.Member.TenantId), new FixedClock(f.Now), new Tenant(), new UnusedDocuments());
        f.Data.Add(new Membership { CompanyId = Guid.NewGuid(), TenantId = Guid.NewGuid(), Status = MembershipStatus.ACTIVE });
        var result = await service.RelationshipsAsync(f.Member.CompanyId, default);
        Assert.Equal(f.Member.TenantId, Assert.Single(result).TenantId);
        Assert.Equal(403, (await Assert.ThrowsAsync<BusinessException>(() => service.RelationshipsAsync(Guid.NewGuid(), default))).Status);
        f.Member.Status = MembershipStatus.CANCELLED;
        Assert.Empty(await service.RelationshipsAsync(f.Member.CompanyId, default));
        await service.CreateAsync(f.Member.CompanyId, new() { TenantId = f.Member.TenantId }, default);
    }
    private sealed class Fixture
    {
        public DateTimeOffset Now { get; }
        public readonly ICompanyStore Store = DispatchProxy.Create<ICompanyStore, TestStore>();
        public List<object> Data => ((TestStore)(object)Store).Rows;
        public Membership Member { get; } = new() { MembershipId = Guid.NewGuid(), TenantId = Guid.NewGuid(), CompanyId = Guid.NewGuid(), Status = MembershipStatus.PENDING_FEE };
        public MembershipPackage Package { get; }
        public MembershipPackageVersion Offer { get; }
        public FakeBilling Billing { get; } = new();
        public MembershipPackageService Packages { get; }
        public MembershipCatalogService Catalog { get; }
        public MembershipPromotionService Promotions { get; }
        private readonly BillingInvoiceStatusHandler _handler;
        public Fixture(DateTimeOffset? now = null)
        {
            Now = now ?? new DateTimeOffset(2026, 10, 13, 0, 0, 0, TimeSpan.Zero);
            Package = new() { PackageId = Guid.NewGuid(), TenantId = Member.TenantId, Status = ActiveStatus.ACTIVE, BillingCycle = "MONTHLY", Price = 10000, CurrentVersion = 1 };
            Offer = new() { PackageVersionId = Guid.NewGuid(), PackageId = Package.PackageId, Name = "Original", Description = "Original description", Price = 10000, BillingCycle = "MONTHLY", Version = 1, CreatedAt = Now };
            Package.CurrentVersionId = Offer.PackageVersionId;
            Data.AddRange([Member, Package, Offer, new Company { CompanyId = Member.CompanyId, Status = CompanyStatus.ACTIVE, VerifiedAt = Now.AddYears(-1) }]);
            Data.Add(new BusinessRegistration { RegistrationId = Guid.NewGuid(), CompanyId = Member.CompanyId, Status = BusinessRegistrationStatus.APPROVED, ReviewedAt = Now });
            var actor = new Actor(Member.CompanyId, Member.TenantId); var clock = Clock = new FixedClock(Now); var tenant = new Tenant();
            Promotions = new(Store, actor, clock);
            Packages = new(Store, actor, clock, Billing, new(Store, new Quota()), tenant, Promotions);
            Catalog = new(Store, actor, clock, tenant, Promotions); _handler = new(Store, clock, Billing);
            Lifecycle = new(Store, actor, clock, new(Store, new Quota()), _handler);
        }
        public MembershipLifecycleService Lifecycle { get; }
        public FixedClock Clock { get; }
        public MembershipLeaveService Leave() => new(Store, Lifecycle, Packages);
        public PackagePurchaseInput Request() => new() { PackageVersionId = Offer.PackageVersionId, ClientRequestId = Guid.NewGuid() };
        public Company Company => Data.OfType<Company>().Single();
        public CompanySuspensionService Suspension(IBusinessActor admin) => new(Store, admin, new FixedClock(Now), _handler);
        public Task<BillingEventResult> Pay(MembershipPackageSubscription term, string status, Guid? invoice = null)
        {
            var payload = new InvoiceStatusChangedV1(invoice ?? term.BillingInvoiceId!.Value, "MEMBERSHIP_FEE", term.SubscriptionId, Member.TenantId,
                "COMPANY", Member.CompanyId, "TENANT", Member.TenantId, "ISSUED", status, Now);
            return _handler.HandleVerifiedBillingAsync(new(Guid.NewGuid(), MembershipBillingRules.StatusChanged, 1, JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Now), default);
        }
    }
    public class TestStore : DispatchProxy
    {
        public List<object> Rows { get; } = [];
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method!.Name)
            {
                case "SerializedAsync": return ((Delegate)args![1]!).DynamicInvoke();
                case "TransactionAsync": return ((Delegate)args![0]!).DynamicInvoke();
                case "FindAsync": return GetType().GetMethod(nameof(Find))!.MakeGenericMethod(method.GetGenericArguments()).Invoke(this, [args![0]]);
                case "ListAsync": return GetType().GetMethod(nameof(List))!.MakeGenericMethod(method.GetGenericArguments()).Invoke(this, [args![0]]);
                case "LockMembershipAsync": return Task.FromResult(Rows.OfType<Membership>().SingleOrDefault(x => x.MembershipId == (Guid)args![0]! && x.TenantId == (Guid)args[1]!));
                case "LockInvitationAsync": return Task.FromResult(Rows.OfType<MembershipInvitation>().SingleOrDefault(x => x.InvitationId == (Guid)args![0]! && (args[2] is null || x.CompanyId == (Guid)args[2]!)));
                case "LockPackageSubscriptionAsync": return Task.FromResult(Rows.OfType<MembershipPackageSubscription>().SingleOrDefault(x => x.SubscriptionId == (Guid)args![0]!));
                case "Add": Rows.Add(args![0]!); return null;
                case "Remove": Rows.Remove(args![0]!); return null;
                case "CountAsync": return GetType().GetMethod(nameof(Count))!.MakeGenericMethod(method.GetGenericArguments()).Invoke(this, [args![0]]);
                case "Touch": ((IVersionedEntity)args![0]!).Version++; return null;
                case "SaveAsync": return Task.CompletedTask;
                default: throw new InvalidOperationException("Unexpected store call: " + method.Name);
            }
        }
        public Task<T?> Find<T>(Expression<Func<T, bool>> predicate) where T : class => Task.FromResult(Rows.OfType<T>().SingleOrDefault(predicate.Compile()));
        public Task<IReadOnlyList<T>> List<T>(Expression<Func<T, bool>> predicate) where T : class => Task.FromResult<IReadOnlyList<T>>(Rows.OfType<T>().Where(predicate.Compile()).ToArray());
        public Task<long> Count<T>(Expression<Func<T, bool>> predicate) where T : class => Task.FromResult((long)Rows.OfType<T>().Count(predicate.Compile()));
    }
    private sealed class Actor(Guid company, Guid tenant) : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task OwnerAsync(Guid id, CancellationToken ct) { Rules.Require(id == company, 403, "DENIED"); return Task.CompletedTask; }
        public Task AssociationAsync(Guid id, CancellationToken ct) { Rules.Require(id == tenant, 403, "DENIED"); return Task.CompletedTask; }
        public Task ApplicantAsync(CancellationToken ct) => Task.CompletedTask;
        public Task SuperAdminAsync(CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class PlatformAdmin : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task SuperAdminAsync(CancellationToken ct) => Task.CompletedTask;
        public Task OwnerAsync(Guid id, CancellationToken ct) => throw new InvalidOperationException();
        public Task AssociationAsync(Guid id, CancellationToken ct) => throw new InvalidOperationException();
        public Task ApplicantAsync(CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public DateTimeOffset Now = now; public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class Tenant : ITargetTenantValidation { public Task<TargetTenantState> ValidateAsync(Guid id, CancellationToken ct) => Task.FromResult(TargetTenantState.ACTIVE); }
    private sealed class UnusedDocuments : IDocumentStorage
    {
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) => throw new InvalidOperationException();
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct) => throw new InvalidOperationException();
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class ApprovedDocumentStorage(Guid registration, BusinessRegistrationDocument document) : IDocumentStorage
    {
        public int Reads { get; private set; }
        public Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct)
        {
            Assert.Equal("registration", kind); Assert.Equal(registration, id);
            Assert.Equal(document.ObjectKey, key); Assert.Equal(document.ChecksumSha256, checksum); Reads++;
            return Task.FromResult(new DocumentDownload([37, 80, 68, 70], "application/pdf", document.FileName));
        }
        public Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct) => throw new InvalidOperationException("Join request must not upload another dossier.");
        public Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct) => throw new InvalidOperationException("Join request must not delete the SA-approved dossier.");
    }
    private sealed class Quota : IPlatformMembershipQuota { public Task<decimal?> LimitAsync(Guid id, CancellationToken ct) => Task.FromResult<decimal?>(null); }
    private sealed class FakeBilling : IBillingMembershipFeeClient
    {
        public Task CancelAsync(Guid tenantId, Guid obligationId, Guid companyId, string reason, CancellationToken ct)
        {
            Rules.Require(Status != "PAID", 409, "PACKAGE_PAYMENT_ALREADY_COLLECTED");
            Rules.Require(_invoices.TryGetValue(obligationId, out var invoice) && invoice.TenantId == tenantId && invoice.PayerId == companyId, 409, "BILLING_CORRELATION_CONFLICT");
            Status = "VOID"; return Task.CompletedTask;
        }
        private readonly Dictionary<Guid, BillingInvoiceReference> _invoices = [];
        public int Creates; public MembershipFeeInvoiceRequestV1? Last; public string Status = "ISSUED"; public bool Unavailable, RejectCreate;
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct)
        {
            if (Unavailable) throw new BusinessException(503, "BILLING_UNAVAILABLE");
            return Task.FromResult(_invoices.TryGetValue(obligationId, out var invoice) ? invoice with { Status = Status } : null);
        }
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct)
        {
            if (Unavailable) throw new BusinessException(503, "BILLING_UNAVAILABLE");
            if (RejectCreate) throw new BusinessException(400, "BILLING_REQUEST_REJECTED");
            Creates++; Last = request;
            var invoice = new BillingInvoiceReference(Guid.NewGuid(), request.TenantId, "MEMBERSHIP_FEE", request.MembershipFeeObligationId, "COMPANY", request.CompanyId, "TENANT", request.TenantId, request.DueAt, Status);
            _invoices[request.MembershipFeeObligationId] = invoice; return Task.FromResult(invoice);
        }
    }
}
