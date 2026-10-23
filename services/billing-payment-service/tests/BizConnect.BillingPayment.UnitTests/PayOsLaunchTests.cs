using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;
public sealed class PayOsLaunchTests
{
    [Fact]
    public async Task MembershipCancellationClosesCheckoutEvenForALegacyVoidedInvoice()
    {
        var store = new Store(); store.Invoice.SourceType = InvoiceSourceType.MEMBERSHIP_FEE; store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        store.Invoice.Status = InvoiceStatus.VOID; payos.QueryStatus = "PENDING";
        var caller = new BizConnect.BillingPayment.Application.Invoices.BillingServiceActor();
        caller.SetVerifiedIdentity(new("company-membership-service", store.Invoice.TenantId, ["billing.membership-fee.cancel"]));
        var result = await service.CancelMembershipAsync(store.Invoice.TenantId, store.Invoice.SourceId, store.Invoice.PayerId, store.Invoice.InvoiceId,
            new(Guid.NewGuid(), "Already voided purchase reconciliation"), caller, default);
        Assert.Equal(InvoiceStatus.VOID, result.Status); Assert.Equal(0, store.Invoice.PaidAmount);
        Assert.Equal(PaymentIntentStatus.CANCELLED, store.Intent!.Status); Assert.Equal(1, payos.Cancels);
        var status = await service.GetAsync(store.Intent.PaymentIntentId, default);
        Assert.Equal(0, status.Invoice.RemainingAmount);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellingUnpaidSubscriptionVoidsInvoiceAndClosesExistingCheckout(bool withCheckout)
    {
        var store = PlatformStore();
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", store.Invoice.TenantId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        if (withCheckout) await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        payos.QueryStatus = "PENDING";
        var caller = PlatformCancellationCaller(store.Invoice.TenantId);
        var request = new CancelPlatformPayment(Guid.NewGuid(), "No longer needed");
        var result = await service.CancelPlatformAsync(store.Invoice.TenantId, store.Invoice.SourceId, store.Invoice.InvoiceId, request, caller, default);
        Assert.Equal(InvoiceStatus.VOID, result.Status); Assert.Equal(withCheckout ? 1 : 0, payos.Cancels);
        if (withCheckout) Assert.Equal(PaymentIntentStatus.CANCELLED, store.Intent!.Status);
        var replay = await service.CancelPlatformAsync(store.Invoice.TenantId, store.Invoice.SourceId, store.Invoice.InvoiceId, request, caller, default);
        Assert.Equal(InvoiceStatus.VOID, replay.Status); Assert.Equal(withCheckout ? 1 : 0, payos.Cancels);
    }
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public async Task UnconfirmedOrCollectedSubscriptionPaymentCannotBeVoided(long providerPaid, bool arrivesDuringCancellation)
    {
        var store = PlatformStore();
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", store.Invoice.TenantId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        payos.QueryStatus = providerPaid > 0 || arrivesDuringCancellation ? "PENDING" : null;
        payos.AmountPaid = providerPaid; payos.PaidOnCancellation = arrivesDuringCancellation ? 1 : 0;
        await Assert.ThrowsAsync<BillingException>(() => service.CancelPlatformAsync(store.Invoice.TenantId, store.Invoice.SourceId,
            store.Invoice.InvoiceId, new(Guid.NewGuid(), "Stop purchase"), PlatformCancellationCaller(store.Invoice.TenantId), default));
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status);
    }
    [Fact]
    public async Task SubscriptionCancellationRejectsPaidInvoiceAndForeignSource()
    {
        var store = PlatformStore(); var payos = new PayOs();
        var service = new PaymentService(store, new BillingActor(), payos, payos, TimeProvider.System, activity: store);
        var caller = PlatformCancellationCaller(store.Invoice.TenantId);
        var request = new CancelPlatformPayment(Guid.NewGuid(), "Stop purchase");
        var mismatch = await Assert.ThrowsAsync<BillingException>(() => service.CancelPlatformAsync(store.Invoice.TenantId, Guid.NewGuid(), store.Invoice.InvoiceId, request, caller, default));
        Assert.Equal("PLATFORM_PAYMENT_SOURCE_MISMATCH", mismatch.Code);
        store.Invoice.PaidAmount = 1; store.Invoice.Status = InvoiceStatus.ISSUED;
        var collected = await Assert.ThrowsAsync<BillingException>(() => service.CancelPlatformAsync(store.Invoice.TenantId, store.Invoice.SourceId, store.Invoice.InvoiceId, request, caller, default));
        Assert.Equal("SUBSCRIPTION_PAYMENT_ALREADY_COLLECTED", collected.Code); Assert.Equal(0, payos.Cancels);
    }
    private static Store PlatformStore()
    {
        var store = new Store(); store.Invoice.SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION;
        store.Invoice.PayerType = PayerType.TENANT; store.Invoice.PayerId = store.Invoice.TenantId;
        store.Invoice.PayeeType = PayeeType.PLATFORM; store.Invoice.PayeeId = null;
        return store;
    }
    private static BizConnect.BillingPayment.Application.Invoices.BillingServiceActor PlatformCancellationCaller(Guid tenant)
    {
        var caller = new BizConnect.BillingPayment.Application.Invoices.BillingServiceActor();
        caller.SetVerifiedIdentity(new("platform-tenant-service", tenant, ["billing.platform-subscription.cancel"]));
        return caller;
    }
    [Fact]
    public async Task InitialRefreshCannotSelectAnIntentOutsideTheResolvedSource()
    {
        var store = new Store(); store.Invoice.SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION;
        store.Invoice.PayerType = PayerType.TENANT; store.Invoice.PayerId = store.Invoice.TenantId;
        store.Invoice.PayeeType = PayeeType.PLATFORM; store.Invoice.PayeeId = null;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", store.Invoice.TenantId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var launch = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        var caller = new BizConnect.BillingPayment.Application.Invoices.BillingServiceActor();
        caller.SetVerifiedIdentity(new("platform-tenant-service", store.Invoice.TenantId, ["billing.platform-subscription.pay"]));
        var error = await Assert.ThrowsAsync<BillingException>(() => service.RefreshPlatformAsync(store.Invoice.TenantId,
            Guid.NewGuid(), store.Invoice.InvoiceId, launch.Intent.PaymentIntentId, caller, default));
        Assert.Equal("PLATFORM_PAYMENT_SOURCE_MISMATCH", error.Code);
        payos.QueryStatus = "CANCELLED";
        var refreshed = await service.RefreshPlatformAsync(store.Invoice.TenantId, store.Invoice.SourceId,
            store.Invoice.InvoiceId, launch.Intent.PaymentIntentId, caller, default);
        Assert.Equal(PaymentIntentStatus.CANCELLED, refreshed.Status);
    }
    [Fact]
    public async Task NineCharacterDescriptionAndReturnReferencesDoNotChangeRetryIdentity()
    {
        var store = new Store { ForbidPlatformLookup = true }; store.Invoice.PayeeId = store.Invoice.TenantId;
        store.Channel!.Status = ActiveStatus.INACTIVE;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs();
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var request = new CreatePaymentIntent(Guid.NewGuid());
        var first = await service.CreateAsync(store.Invoice.InvoiceId, request, default);
        Assert.Equal(PaymentIntentStatus.PENDING, first.Intent.Status);
        Assert.InRange(payos.Order!.OrderCode, 1, 9007199254740991);
        Assert.Equal(9, payos.Order.Description.Length);
        Assert.Contains("paymentIntentId=" + first.Intent.PaymentIntentId.ToString("D"), payos.Destination!.ReturnUrl.Query);
        Assert.Contains("paymentIntentId=" + first.Intent.PaymentIntentId.ToString("D"), payos.Destination.CancelUrl.Query);
        var originalChannel = store.Intent!.PaymentChannelId;
        store.Channel = new() { PaymentChannelId = Guid.NewGuid(), Code = "PAYOS", ProviderCode = PaymentProvider.PAYOS };
        var retry = await service.CreateAsync(store.Invoice.InvoiceId, request, default);
        Assert.Equal(first.Intent.PaymentIntentId, retry.Intent.PaymentIntentId);
        Assert.Equal(originalChannel,store.Intent.PaymentChannelId);
        Assert.Equal(1, payos.Creates);
        Assert.Equal(first.PayUrl, retry.PayUrl);
    }
    [Fact]
    public async Task DifferentRequestForSameInvoiceReusesOpenCheckoutAndItsIdentity()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var first = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        var retry = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        Assert.Equal(first.Intent.PaymentIntentId, retry.Intent.PaymentIntentId);
        Assert.Equal(first.Intent.ClientRequestId, retry.Intent.ClientRequestId);
        Assert.Equal(first.PayUrl, retry.PayUrl); Assert.Equal(1, payos.Creates);
    }
    [Fact]
    public async Task LinkCancelledAtPayOsClosesItsInvoiceAndCannotBeReopened()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var first = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        // The payer pressed "Hủy" on the PayOS page without coming back: PayOS knows, Billing does not yet.
        payos.QueryStatus = "CANCELLED";
        var resumed = await service.CreateAsync(store.Invoice.InvoiceId, new(first.Intent.ClientRequestId), default);
        Assert.Equal(PaymentIntentStatus.CANCELLED, resumed.Intent.Status); Assert.Null(resumed.PayUrl);
        var closed = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        Assert.Equal("INVOICE_NOT_PAYABLE", closed.Code); Assert.Equal(1, payos.Creates);
    }
    [Fact]
    public async Task ResumingAPendingLinkAsksPayOsAndKeepsTheSameCheckout()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var first = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        payos.QueryStatus = "PENDING";
        var resumed = await service.CreateAsync(store.Invoice.InvoiceId, new(first.Intent.ClientRequestId), default);
        Assert.Equal(first.Intent.PaymentIntentId, resumed.Intent.PaymentIntentId);
        Assert.Equal(first.PayUrl, resumed.PayUrl); Assert.Equal(1, payos.Creates);
    }
    [Fact]
    public async Task EveryCheckoutExpiresWithItsInvoiceAndReturnsToTheRequestedPage()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        store.Invoice.SourceType = InvoiceSourceType.MEMBERSHIP_FEE; store.Invoice.DueAt = DateTimeOffset.UtcNow.AddDays(5);
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        Assert.Equal("INVALID_RETURN_PATH", (await Assert.ThrowsAsync<BillingException>(() =>
            service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid(), ReturnPath: "//evil.example/business/"), default))).Code);
        Assert.Equal(400, (await Assert.ThrowsAsync<BillingException>(() =>
            service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid(), ReturnPath: "/admin/billing"), default))).Status);
        var launch = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid(), ReturnPath: "/business/payments/membership/m1"), default);
        Assert.Equal(store.Invoice.DueAt!.Value.ToUnixTimeSeconds(), payos.Order!.ExpiresAt!.Value.ToUnixTimeSeconds());
        Assert.Equal(payos.Order.ExpiresAt, store.Intent!.ExpiresAt);
        Assert.Contains("returnPath=%2Fbusiness%2Fpayments%2Fmembership%2Fm1", payos.Destination!.ReturnUrl.Query);
        Assert.Contains("returnPath=%2Fbusiness%2Fpayments%2Fmembership%2Fm1", payos.Destination.CancelUrl.Query);
        var status = await service.GetAsync(launch.Intent.PaymentIntentId, default);
        Assert.Equal(InvoiceSourceType.MEMBERSHIP_FEE, status.Invoice.SourceType);
        Assert.Equal(store.Invoice.SourceId, status.Invoice.SourceId); Assert.Equal(store.Invoice.TenantId, status.Invoice.TenantId);
    }
    [Fact]
    public async Task LostCheckoutResponseRecoversFromProviderWithoutCreatingAnotherOrder()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var request = new CreatePaymentIntent(Guid.NewGuid());
        var first = await service.CreateAsync(store.Invoice.InvoiceId, request, default);
        store.Intent!.CheckoutUrl = null; store.Intent.Status = PaymentIntentStatus.CREATED;
        payos.QueryStatus = "PENDING";
        var recovered = await service.CreateAsync(store.Invoice.InvoiceId, request, default);
        Assert.Equal(first.Intent.PaymentIntentId, recovered.Intent.PaymentIntentId);
        Assert.Equal("https://pay.payos.vn/web/recovered", recovered.PayUrl);
        Assert.Equal(1, payos.Creates);
    }
    [Fact]
    public async Task InterruptedCreationRetriesTheSameReservedOrderOnlyAfterProviderReportsItMissing()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs { CreateError = "PAYOS_UNAVAILABLE" };
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        var original = store.Intent!; var order = payos.Order!.OrderCode;
        Assert.Equal(PaymentIntentStatus.CREATED, original.Status); Assert.Null(original.CheckoutUrl);
        payos.CreateError = null; payos.QueryError = "PAYOS_ORDER_NOT_FOUND";
        var recovered = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        Assert.Equal(original.PaymentIntentId, recovered.Intent.PaymentIntentId);
        Assert.Equal(order, payos.Order.OrderCode); Assert.Equal(2, payos.Creates);
        Assert.Equal(PaymentIntentStatus.PENDING, recovered.Intent.Status); Assert.NotNull(recovered.PayUrl);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Empty(store.Transactions);
    }

    [Theory]
    [InlineData("PAYOS_QUERY_FAILED", PaymentIntentStatus.CREATED, false, false)]
    [InlineData("PAYOS_ORDER_NOT_FOUND", PaymentIntentStatus.PENDING, false, false)]
    [InlineData("PAYOS_ORDER_NOT_FOUND", PaymentIntentStatus.CREATED, true, false)]
    [InlineData("PAYOS_ORDER_NOT_FOUND", PaymentIntentStatus.CREATED, false, true)]
    public async Task MissingOrderRecoveryDoesNotReplaceKnownLinksOrCollectedMoney(string error, PaymentIntentStatus status, bool linked, bool collected)
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs { CreateError = "PAYOS_UNAVAILABLE" };
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var request = new CreatePaymentIntent(Guid.NewGuid());
        await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, request, default));
        store.Intent!.Status = status; store.Intent.CheckoutUrl = linked ? "https://pay.payos.vn/web/test" : null;
        store.Intent.ProviderAmountPaid = collected ? 100 : null;
        payos.CreateError = null; payos.QueryError = error;
        Assert.Equal(error, (await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, request, default))).Code);
        Assert.Equal(1, payos.Creates);
    }

    [Theory]
    [InlineData("CANCELLED", PaymentIntentStatus.CANCELLED, 0)]
    [InlineData("EXPIRED", PaymentIntentStatus.EXPIRED, 0)]
    [InlineData("UNDERPAID", PaymentIntentStatus.PENDING, 100)]
    public async Task ProviderStatePreservesCancellationExpiryAndCollectedAmount(string providerStatus, PaymentIntentStatus status, long paid)
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var first = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        payos.QueryStatus = providerStatus; payos.AmountPaid = paid;
        var refreshed = await service.RefreshAsync(first.Intent.PaymentIntentId, default);
        Assert.Equal(status, refreshed.Status); Assert.Equal(providerStatus, refreshed.ProviderStatus);
        Assert.Equal((decimal)paid, refreshed.ProviderAmountPaid); Assert.Equal(paid > 0 ? InvoiceStatus.ISSUED : InvoiceStatus.VOID, store.Invoice.Status);
        if (paid > 0)
        {
            var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
            Assert.Equal("PAYMENT_REQUIRES_RECONCILIATION", error.Code); Assert.Equal(1, payos.Creates);
        }
    }
    [Fact]
    public async Task TenantWithoutSelectedMerchantDoesNotUsePlatformCredentials()
    {
        var store = new Store { ForbidPlatformLookup = true, HasTenantDefault = false };
        store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(),"BUSINESS_OWNER","SYSTEM","COMPANY",store.Invoice.PayerId));
        var payos = new PayOs();
        var service = new PaymentService(store,actor,payos,payos,TimeProvider.System, activity: store);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId,new(Guid.NewGuid()),default));
        Assert.Equal("TENANT_PAYMENT_CONFIGURATION_NOT_AVAILABLE",error.Code);
        Assert.Null(store.Intent); Assert.Equal(0,payos.Creates);
    }
    [Fact]
    public async Task SuspendedCompanyCannotStartAPaymentButAnEarlierRequestIsStillReturned()
    {
        var store = new Store { ForbidPlatformLookup = true }; store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs();
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var earlier = new CreatePaymentIntent(Guid.NewGuid());
        var first = await service.CreateAsync(store.Invoice.InvoiceId, earlier, default);
        store.Held = true;
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        Assert.Equal("PAYER_ON_HOLD", error.Code); Assert.Equal(409, error.Status);
        Assert.Equal(first.Intent.PaymentIntentId, (await service.CreateAsync(store.Invoice.InvoiceId, earlier, default)).Intent.PaymentIntentId);
        Assert.Equal(1, payos.Creates);
    }
    [Fact]
    public async Task MissingPlatformChannelReportsPayOsChannelNotActive()
    {
        var store = new Store { Channel = null };
        store.Invoice.SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION;
        store.Invoice.PayerType = PayerType.TENANT;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", store.Invoice.PayerId));
        var service = new PaymentService(store, actor, null!, null!, TimeProvider.System, activity: store);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        Assert.Equal("PAYOS_CHANNEL_NOT_ACTIVE", error.Code);
        Assert.Null(store.Intent);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MerchantChangeKeepsPendingIntentOnOriginalCredentialVersion(bool platform)
    {
        var store = new Store();
        var credential = new MerchantCredential { MerchantCredentialId = Guid.NewGuid(), ScopeType = platform ? "PLATFORM" : "TENANT",
            ScopeId = platform ? Guid.Empty : store.Invoice.TenantId, PaymentChannelId = store.Channel!.PaymentChannelId,
            ProviderCode = PaymentProvider.PAYOS, MerchantId = "test-client", IsCurrent = true };
        var reference = MerchantReferences.Of(credential.MerchantCredentialId);
        if (platform)
        {
            store.Invoice.SourceType = InvoiceSourceType.PLATFORM_SUBSCRIPTION; store.Invoice.PayerType = PayerType.TENANT;
            store.Invoice.PayerId = store.Invoice.TenantId; store.Invoice.PayeeType = PayeeType.PLATFORM;
        }
        else
        {
            store.Invoice.PayeeId = store.Invoice.TenantId;
            store.OverrideConfiguration = new() { TenantPaymentConfigurationId = Guid.NewGuid(), TenantId = store.Invoice.TenantId,
                PaymentChannelId = store.Channel.PaymentChannelId, DestinationType = DestinationType.MERCHANT_ACCOUNT,
                DestinationReference = "test-client", SecretReference = reference, IsDefault = true, Status = ActiveStatus.ACTIVE };
            credential.TenantPaymentConfigurationId = store.OverrideConfiguration.TenantPaymentConfigurationId;
        }
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), platform ? "ASSOCIATION_ADMIN" : "BUSINESS_OWNER",
            "SYSTEM", platform ? "TENANT" : "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs { PlatformReference = reference };
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System,
            merchants: new Credentials(credential), activity: store);
        var launch = await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        Assert.Equal(credential.MerchantCredentialId, store.Intent!.MerchantCredentialId);
        credential.IsCurrent = false;
        payos.PlatformClient = "new-client"; payos.PlatformReference = "secret://replacement";
        if (store.OverrideConfiguration is { } configuration) { configuration.DestinationReference = "new-client"; configuration.SecretReference = "secret://replacement"; }
        var error = await Assert.ThrowsAsync<BillingException>(() => service.RefreshAsync(launch.Intent.PaymentIntentId, default));
        Assert.Equal("CONTROLLED_QUERY", error.Code);
        Assert.Equal("test-client", payos.Destination!.ClientId); Assert.Equal(reference, payos.Destination.SecretReference);
        Assert.Equal(1, payos.Creates);
    }
    [Theory]
    [InlineData(1, "PENDING")]
    [InlineData(50000, "PAID")]
    public async Task EventCancellationRejectsAnyCollectedMoney(long paid, string status)
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        payos.QueryStatus = status; payos.AmountPaid = paid;
        var caller = new BizConnect.BillingPayment.Application.Invoices.BillingServiceActor();
        caller.SetVerifiedIdentity(new("community-event-service", store.Invoice.TenantId, ["billing.event-fee.create"]));
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CancelEventFeesAsync(store.Invoice.TenantId,
            Guid.NewGuid(), [store.Invoice.SourceId], caller, default));
        Assert.Equal("EVENT_PAYMENT_ALREADY_COLLECTED", error.Code);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Equal(0, payos.Cancels);
    }
    [Fact]
    public async Task EventCancellationRequiresProviderClosureAndBlocksNewCheckout()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        payos.QueryStatus = "PENDING";
        var caller = new BizConnect.BillingPayment.Application.Invoices.BillingServiceActor();
        caller.SetVerifiedIdentity(new("community-event-service", store.Invoice.TenantId, ["billing.event-fee.create"]));
        await service.CancelEventFeesAsync(store.Invoice.TenantId, Guid.NewGuid(), [store.Invoice.SourceId], caller, default);
        Assert.Equal(1, payos.Cancels); Assert.Equal(InvoiceStatus.VOID, store.Invoice.Status);
        Assert.Equal(PaymentIntentStatus.CANCELLED, store.Intent!.Status);
        await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        Assert.Equal(1, payos.Creates);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnknownProviderOrMoneyArrivingDuringCancellationNeverVoidsTheInvoice(bool arrivingPayment)
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        if (arrivingPayment) { payos.QueryStatus = "PENDING"; payos.PaidOnCancellation = 1; }
        var caller = new BizConnect.BillingPayment.Application.Invoices.BillingServiceActor();
        caller.SetVerifiedIdentity(new("community-event-service", store.Invoice.TenantId, ["billing.event-fee.create"]));
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CancelEventFeesAsync(store.Invoice.TenantId,
            Guid.NewGuid(), [store.Invoice.SourceId], caller, default));
        Assert.Equal(arrivingPayment ? "EVENT_PAYMENT_ALREADY_COLLECTED" : "CONTROLLED_QUERY", error.Code);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status);
        Assert.Equal(PaymentIntentStatus.PENDING, store.Intent!.Status);
    }

    [Fact]
    public async Task ExpiredEventHoldCannotCreateProviderOrder()
    {
        var store = new Store(); store.Invoice.PayeeId = store.Invoice.TenantId; store.Invoice.DueAt = DateTimeOffset.UtcNow.AddSeconds(-1);
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        Assert.Equal("EVENT_PAYMENT_HOLD_EXPIRED", error.Code); Assert.Equal(0, payos.Creates);
    }
    [Fact]
    public async Task ForeignTenantCannotCancelEventInvoice()
    {
        var store = new Store(); var payos = new PayOs(); var service = new PaymentService(store, new BillingActor(), payos, payos, TimeProvider.System, activity: store);
        var caller = new BizConnect.BillingPayment.Application.Invoices.BillingServiceActor();
        caller.SetVerifiedIdentity(new("community-event-service", Guid.NewGuid(), ["billing.event-fee.create"]));
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CancelEventFeesAsync(store.Invoice.TenantId, Guid.NewGuid(), [store.Invoice.SourceId], caller, default));
        Assert.Equal(403, error.Status); Assert.Equal(0, payos.Cancels);
    }

    [Fact]
    public async Task PayOsCancellationVoidsUnpaidMembershipAndPublishesOnce()
    {
        var (store, payos, service) = await MembershipCheckout();
        payos.QueryStatus = "CANCELLED";
        var result = await service.RefreshAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(PaymentIntentStatus.CANCELLED, result.Status);
        Assert.Equal(InvoiceStatus.VOID, store.Invoice.Status);
        Assert.Equal(0, payos.Cancels);
        var history = Assert.Single(store.Histories);
        Assert.Equal(InvoiceStatus.ISSUED, history.FromStatus);
        Assert.Equal(InvoiceStatus.VOID, history.ToStatus);
        var outgoing = Assert.Single(store.Outgoing);
        using var payload = JsonDocument.Parse(outgoing.Payload);
        Assert.Equal("VOID", payload.RootElement.GetProperty("toStatus").GetString());
        Assert.Equal(store.Invoice.SourceId, payload.RootElement.GetProperty("sourceId").GetGuid());
        await service.RefreshAsync(store.Intent.PaymentIntentId, default);
        Assert.Single(store.Histories); Assert.Single(store.Outgoing);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        Assert.Equal("INVOICE_NOT_PAYABLE", error.Code);
    }
    [Theory]
    [InlineData("PENDING", 0)]
    [InlineData("PROCESSING", 0)]
    [InlineData("CANCELLED", 1000)]
    [InlineData("PAID", 1000)]
    public async Task UnconfirmedCancellationOrProviderFundsKeepsMembershipInvoice(string status, long paid)
    {
        var (store, payos, service) = await MembershipCheckout();
        payos.QueryStatus = status; payos.AmountPaid = paid;
        await service.RefreshAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status);
        Assert.Empty(store.Outgoing); Assert.Equal(0, payos.Cancels);
    }
    [Fact]
    public async Task ARepeatedCancellationCannotErasePreviouslyObservedProviderFunds()
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Intent!.ProviderAmountPaid = 1000; payos.QueryStatus = "CANCELLED";
        await service.RefreshAsync(store.Intent.PaymentIntentId, default);
        await service.RefreshAsync(store.Intent.PaymentIntentId, default);
        Assert.Equal(1000, store.Intent.ProviderAmountPaid);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Empty(store.Outgoing);
    }
    [Fact]
    public async Task UnknownPayOsStateCannotCancelMembership()
    {
        var (store, _, service) = await MembershipCheckout();
        var error = await Assert.ThrowsAsync<BillingException>(() => service.RefreshAsync(store.Intent!.PaymentIntentId, default));
        Assert.Equal("CONTROLLED_QUERY", error.Code);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Empty(store.Outgoing);
    }
    [Theory]
    [InlineData(PaymentIntentStatus.CREATED, 0)]
    [InlineData(PaymentIntentStatus.PENDING, 0)]
    [InlineData(PaymentIntentStatus.SUCCEEDED, 0)]
    [InlineData(PaymentIntentStatus.FAILED, 1000)]
    public async Task CancellingOldAttemptCannotCloseAnotherCheckoutOrDiscardMoney(PaymentIntentStatus status, long paid)
    {
        var (store, payos, service) = await MembershipCheckout();
        var other = OtherAttempt(store); other.Status = status; other.ProviderAmountPaid = paid;
        store.OtherIntents.Add(other); payos.QueryStatus = "CANCELLED";
        await service.RefreshAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status);
        Assert.Equal(status, other.Status); Assert.Empty(store.Outgoing); Assert.Equal(0, payos.Cancels);
    }
    [Theory]
    [InlineData("CANCELLED", 0, true)]
    [InlineData("EXPIRED", 0, true)]
    [InlineData("PENDING", 0, false)]
    [InlineData("CANCELLED", 1, false)]
    public async Task OtherTerminalAttemptsAreVerifiedBeforeClosingMembership(string status, long paid, bool closes)
    {
        var (store, payos, service) = await MembershipCheckout();
        var other = OtherAttempt(store); store.OtherIntents.Add(other);
        payos.QueryStatus = "CANCELLED";
        payos.States[long.Parse(other.ProviderReference!)] = new(long.Parse(other.ProviderReference!), 50000, paid, status, null, null);
        await service.RefreshAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(closes ? InvoiceStatus.VOID : InvoiceStatus.ISSUED, store.Invoice.Status);
        Assert.Equal(closes ? 1 : 0, store.Outgoing.Count); Assert.Equal(0, payos.Cancels);
    }
    [Theory]
    [InlineData(InvoiceStatus.ISSUED, 1000)]
    [InlineData(InvoiceStatus.PAID, 50000)]
    public async Task PayOsCancellationCannotVoidAnInvoiceWithCollectedMoney(InvoiceStatus status, decimal paid)
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Invoice.Status = status; store.Invoice.PaidAmount = paid; payos.QueryStatus = "CANCELLED";
        await service.RefreshAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(status, store.Invoice.Status); Assert.Equal(paid, store.Invoice.PaidAmount); Assert.Empty(store.Outgoing);
    }
    [Theory]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE)]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION)]
    [InlineData(InvoiceSourceType.EVENT_FEE)]
    public async Task PayOsCancellationClosesEverySupportedUnpaidSource(InvoiceSourceType source)
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Invoice.SourceType = source;
        if (source == InvoiceSourceType.PLATFORM_SUBSCRIPTION) { store.Invoice.PayerType = PayerType.TENANT; store.Invoice.PayerId = store.Invoice.TenantId; store.Invoice.PayeeType = PayeeType.PLATFORM; store.Invoice.PayeeId = null; }
        payos.QueryStatus = "CANCELLED";
        await service.SynchronizeKnownAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(InvoiceStatus.VOID, store.Invoice.Status); Assert.Single(store.Outgoing);
    }
    [Fact]
    public async Task ForeignCompanyCannotSynchronizeMembershipCancellation()
    {
        var (store, payos, _) = await MembershipCheckout();
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", Guid.NewGuid()));
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        payos.QueryStatus = "CANCELLED";
        var error = await Assert.ThrowsAsync<BillingException>(() => service.RefreshAsync(store.Intent!.PaymentIntentId, default));
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", error.Code);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Empty(store.Outgoing);
    }
    [Theory]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE)]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION)]
    [InlineData(InvoiceSourceType.EVENT_FEE)]
    public async Task ProviderExpiryClosesUnpaidInvoiceForEachSource(InvoiceSourceType source)
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Invoice.SourceType = source; payos.QueryStatus = "EXPIRED";
        await service.SynchronizeKnownAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(InvoiceStatus.VOID, store.Invoice.Status); Assert.Single(store.Outgoing);
    }
    [Theory]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE)]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION)]
    [InlineData(InvoiceSourceType.EVENT_FEE)]
    public async Task LegacyOpenProviderLinkIsClosedWhenInvoiceDeadlinePasses(InvoiceSourceType source)
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Invoice.SourceType = source; store.Invoice.DueAt = DateTimeOffset.UtcNow.AddSeconds(-1); payos.QueryStatus = "PENDING";
        await service.SynchronizeKnownAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(1, payos.Cancels); Assert.Equal(InvoiceStatus.VOID, store.Invoice.Status);
    }
    [Fact]
    public async Task BackgroundProviderFailureRecordsBackoffWithoutChangingFinancialState()
    {
        var (store, _, service) = await MembershipCheckout();
        var error = await Assert.ThrowsAsync<BillingException>(() => service.SynchronizeKnownAsync(store.Intent!.PaymentIntentId, default));
        Assert.Equal("CONTROLLED_QUERY", error.Code); Assert.NotNull(store.Intent!.ProviderSyncedAt);
        Assert.Equal(PaymentIntentStatus.PENDING, store.Intent.Status); Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status);
    }
    [Fact]
    public async Task VerifiedMetadataPreservesProviderCreationAndInvoiceIdentity()
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Invoice.InvoiceNumber = "INV-full-test-number";
        var created = DateTimeOffset.UtcNow.AddMinutes(-1);
        var cancelled = DateTimeOffset.UtcNow.AddSeconds(-1);
        payos.States[long.Parse(store.Intent!.ProviderReference!)] = new(long.Parse(store.Intent.ProviderReference!), 50000, 0, "CANCELLED", null, null,
            Details: new("link-id", "payment description", created, cancelled, "Buyer cancelled", 50000, []));
        var result = await service.RefreshAsync(store.Intent.PaymentIntentId, default);
        Assert.Equal(created, result.ProviderDetails!.CreatedAt); Assert.Equal(cancelled, result.ProviderDetails.CancelledAt);
        Assert.NotNull(result.ProviderSyncedAt);
        var status = await service.GetAsync(store.Intent.PaymentIntentId, default);
        Assert.Equal(store.Invoice.InvoiceNumber, status.Invoice.InvoiceNumber);
        Assert.Equal(store.Invoice.DueAt, status.Invoice.DueAt);
    }
    [Fact]
    public async Task LateMoneyIsRetainedForReconciliationWithoutReopeningVoidedPurchase()
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Invoice.Status = InvoiceStatus.VOID; store.Intent!.Status = PaymentIntentStatus.CANCELLED;
        payos.QueryStatus = "PAID"; payos.AmountPaid = 50000; payos.PaidAt = DateTimeOffset.UtcNow;
        var status = await service.RefreshAsync(store.Intent.PaymentIntentId, default);
        Assert.Equal("PAID", status.ProviderStatus); Assert.Equal(50000, status.ProviderAmountPaid);
        Assert.Equal(InvoiceStatus.VOID, store.Invoice.Status); Assert.Equal(0, store.Invoice.PaidAmount);
        Assert.Empty(store.Transactions); Assert.Empty(store.Outgoing);
    }
    [Fact]
    public async Task InvoiceAndTransactionPaymentTimeUseProviderTimeRatherThanRefreshTime()
    {
        var (store, payos, service) = await MembershipCheckout();
        payos.QueryStatus = "PAID"; payos.AmountPaid = 50000; payos.PaidAt = DateTimeOffset.UtcNow.AddSeconds(-1);
        await service.RefreshAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(InvoiceStatus.PAID, store.Invoice.Status);
        Assert.Equal(payos.PaidAt.Value.UtcTicks / 10, store.Invoice.PaidAt!.Value.UtcTicks / 10);
        var transaction = Assert.Single(store.Transactions);
        Assert.Equal(store.Invoice.PaidAt, transaction.OccurredAt); Assert.True(transaction.VerifiedAt > transaction.OccurredAt);
    }
    [Fact]
    public async Task ProviderMoneyWithoutTimeRemainsVisibleWithoutInventingSettlement()
    {
        var (store, payos, service) = await MembershipCheckout();
        payos.QueryStatus = "PAID"; payos.AmountPaid = 50000;
        var result = await service.RefreshAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(50000, result.ProviderAmountPaid); Assert.Equal("PAID", result.ProviderStatus);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Null(store.Invoice.PaidAt);
        Assert.Empty(store.Transactions);
    }
    [Fact]
    public async Task HistoricalPaymentTimeCorrectionIsAuditedWithoutDuplicatingMoney()
    {
        var (store, payos, service) = await MembershipCheckout();
        payos.QueryStatus = "PAID"; payos.AmountPaid = 50000; payos.PaidAt = DateTimeOffset.UtcNow.AddSeconds(-1);
        await service.RefreshAsync(store.Intent!.PaymentIntentId, default);
        store.Transactions.Single().OccurredAt = DateTimeOffset.UtcNow;
        store.Invoice.PaidAt = store.Transactions.Single().OccurredAt;
        await service.RefreshAsync(store.Intent.PaymentIntentId, default);
        await service.RefreshAsync(store.Intent.PaymentIntentId, default);
        Assert.Single(store.Transactions); Assert.Equal(2, store.Histories.Count);
        Assert.Equal(store.Transactions.Single().OccurredAt, store.Invoice.PaidAt);
        Assert.Contains("reconciled", store.Histories.Last().Reason);
    }
    [Theory]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE)]
    [InlineData(InvoiceSourceType.EVENT_FEE)]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION)]
    public async Task VerifiedSettlementAtomicallyIssuesOneReceiptAndRecoversAMissingOneOnReplay(InvoiceSourceType source)
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Invoice.SourceType = source;
        payos.QueryStatus = "PAID"; payos.AmountPaid = 50000; payos.PaidAt = DateTimeOffset.UtcNow;
        await service.SynchronizeKnownAsync(store.Intent!.PaymentIntentId, default);
        var receipt = Assert.Single(store.Receipts); var transaction = Assert.Single(store.Transactions);
        Assert.Equal(store.Invoice.InvoiceId, receipt.InvoiceId); Assert.Equal(transaction.PaymentTransactionId, receipt.PaymentTransactionId);
        Assert.Equal("RC-" + transaction.PaymentTransactionId.ToString("N"), receipt.ReceiptNumber);
        await service.SynchronizeKnownAsync(store.Intent.PaymentIntentId, default);
        Assert.Same(receipt, Assert.Single(store.Receipts)); Assert.Single(store.Transactions);
        store.Receipts.Clear();
        await service.SynchronizeKnownAsync(store.Intent.PaymentIntentId, default);
        Assert.Equal(receipt.ReceiptNumber, Assert.Single(store.Receipts).ReceiptNumber); Assert.Single(store.Transactions);
    }
    [Theory]
    [InlineData("PENDING", 0)]
    [InlineData("UNDERPAID", 1000)]
    [InlineData("CANCELLED", 0)]
    public async Task UnsettledProviderStateNeverIssuesAReceipt(string status, long paid)
    {
        var (store, payos, service) = await MembershipCheckout();
        payos.QueryStatus = status; payos.AmountPaid = paid;
        await service.SynchronizeKnownAsync(store.Intent!.PaymentIntentId, default);
        Assert.Empty(store.Receipts); Assert.Empty(store.Transactions);
    }
    private static async Task<(Store, PayOs, PaymentService)> MembershipCheckout()
    {
        var store = new Store(); store.Invoice.SourceType = InvoiceSourceType.MEMBERSHIP_FEE; store.Invoice.PayeeId = store.Invoice.TenantId;
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs(); var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        await service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default);
        return (store, payos, service);
    }
    private static PaymentIntent OtherAttempt(Store store) => new()
    {
        PaymentIntentId = Guid.NewGuid(), InvoiceId = store.Invoice.InvoiceId, ClientRequestId = Guid.NewGuid(),
        PaymentChannelId = store.Intent!.PaymentChannelId, TenantPaymentConfigurationId = store.Intent.TenantPaymentConfigurationId,
        DestinationReferenceSnapshot = store.Intent.DestinationReferenceSnapshot, ProviderReference = "42",
        RequestedAmount = 50000, Status = PaymentIntentStatus.FAILED
    };

    [Theory]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE, "UNDERPAID")]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE, "PENDING")]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE, "PAID")]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION, "UNDERPAID")]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION, "PENDING")]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION, "PAID")]
    [InlineData(InvoiceSourceType.EVENT_FEE, "UNDERPAID")]
    [InlineData(InvoiceSourceType.EVENT_FEE, "PENDING")]
    [InlineData(InvoiceSourceType.EVENT_FEE, "PAID")]
    public async Task UnderpaymentKeepsInvoiceUnpaidUntilSameOrderIsFullyVerified(InvoiceSourceType source, string status)
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Invoice.SourceType = source;
        payos.QueryStatus = status; payos.AmountPaid = 10000;
        await service.SynchronizeKnownAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Equal(0, store.Invoice.PaidAmount);
        Assert.Null(store.Invoice.PaidAt); Assert.Empty(store.Transactions); Assert.Empty(store.Allocations); Assert.Empty(store.Outgoing);
        Assert.Equal(10000, store.Intent.ProviderAmountPaid);
        payos.QueryStatus = "PAID"; payos.AmountPaid = 50000; payos.PaidAt = DateTimeOffset.UtcNow;
        await service.SynchronizeKnownAsync(store.Intent.PaymentIntentId, default);
        await service.SynchronizeKnownAsync(store.Intent.PaymentIntentId, default);
        Assert.Equal(InvoiceStatus.PAID, store.Invoice.Status); Assert.Equal(50000, store.Invoice.PaidAmount);
        Assert.Single(store.Transactions); Assert.Single(store.Allocations); Assert.Single(store.Outgoing);
        Assert.Equal(1, payos.Creates);
    }
    [Fact]
    public async Task SmallerPersistedOrderCannotSettlePartOfInvoice()
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Intent!.RequestedAmount = 20000;
        payos.States[long.Parse(store.Intent.ProviderReference!)] = new(long.Parse(store.Intent.ProviderReference!), 20000, 20000,
            "PAID", "partial-bank-reference", DateTimeOffset.UtcNow);
        var result = await service.RefreshAsync(store.Intent.PaymentIntentId, default);
        Assert.Equal("PAID", result.ProviderStatus); Assert.Equal(20000, result.ProviderAmountPaid);
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Equal(0, store.Invoice.PaidAmount);
        Assert.Empty(store.Transactions); Assert.Empty(store.Allocations); Assert.Empty(store.Outgoing);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        Assert.Equal("PAYMENT_REQUIRES_RECONCILIATION", error.Code);
    }
    [Theory]
    [InlineData("SUPER_ADMIN", "PLATFORM")]
    [InlineData("ASSOCIATION_ADMIN", "TENANT")]
    public async Task VerifiedInvoiceReaderCanSynchronizeButCannotStartThePayersCheckout(string role, string scope)
    {
        var (store, payos, _) = await MembershipCheckout();
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, "SYSTEM", scope, scope == "TENANT" ? store.Invoice.TenantId : null));
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        payos.QueryStatus = "CANCELLED";
        await service.RefreshAsync(store.Intent!.PaymentIntentId, default);
        Assert.Equal("CANCELLED", store.Intent.ProviderStatus); Assert.Equal(InvoiceStatus.VOID, store.Invoice.Status);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CreateAsync(store.Invoice.InvoiceId, new(Guid.NewGuid()), default));
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", error.Code); Assert.Equal(1, payos.Creates);
    }
    [Theory]
    [InlineData("ASSOCIATION_ADMIN", "SYSTEM")]
    [InlineData("ASSOCIATION_ADMIN", "CUSTOM")]
    public async Task ForeignOrCustomAssociationContextCannotSynchronizeInvoice(string role, string kind)
    {
        var (store, payos, _) = await MembershipCheckout();
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, kind, "TENANT", Guid.NewGuid()));
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        payos.QueryStatus = "CANCELLED";
        var syncedAt = store.Intent!.ProviderSyncedAt;
        var error = await Assert.ThrowsAsync<BillingException>(() => service.RefreshAsync(store.Intent.PaymentIntentId, default));
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", error.Code); Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status);
        Assert.Equal(syncedAt, store.Intent.ProviderSyncedAt);
    }
    [Theory]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION, PaymentIntentStatus.CANCELLED)]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION, PaymentIntentStatus.EXPIRED)]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION, PaymentIntentStatus.FAILED)]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE, PaymentIntentStatus.CANCELLED)]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE, PaymentIntentStatus.EXPIRED)]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE, PaymentIntentStatus.FAILED)]
    [InlineData(InvoiceSourceType.EVENT_FEE, PaymentIntentStatus.CANCELLED)]
    [InlineData(InvoiceSourceType.EVENT_FEE, PaymentIntentStatus.EXPIRED)]
    [InlineData(InvoiceSourceType.EVENT_FEE, PaymentIntentStatus.FAILED)]
    public async Task ClosedOrdersStillSynchronizeProviderFactsWithoutRevivingCancelledPurchase(InvoiceSourceType source, PaymentIntentStatus status)
    {
        var (store, payos, service) = await MembershipCheckout();
        store.Invoice.SourceType = source; store.Invoice.Status = InvoiceStatus.VOID; store.Intent!.Status = status;
        payos.QueryStatus = "PAID"; payos.AmountPaid = 50000; payos.PaidAt = DateTimeOffset.UtcNow;
        await service.SynchronizeKnownAsync(store.Intent.PaymentIntentId, default);
        await service.SynchronizeKnownAsync(store.Intent.PaymentIntentId, default);
        Assert.Equal("PAID", store.Intent.ProviderStatus); Assert.Equal(50000, store.Intent.ProviderAmountPaid);
        Assert.NotNull(store.Intent.ProviderSyncedAt); Assert.Equal(status, store.Intent.Status);
        Assert.Equal(InvoiceStatus.VOID, store.Invoice.Status); Assert.Equal(0, store.Invoice.PaidAmount);
        Assert.Empty(store.Transactions); Assert.Empty(store.Allocations); Assert.Empty(store.Outgoing);
    }
    [Theory]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION, "SUPER_ADMIN")]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE, "ASSOCIATION_ADMIN")]
    [InlineData(InvoiceSourceType.EVENT_FEE, "ASSOCIATION_ADMIN")]
    public async Task ReceiverCanVoidUnpaidInvoiceAfterPayOsClosure(InvoiceSourceType source, string role)
    {
        var (store, payos, _) = await MembershipCheckout();
        store.Invoice.SourceType = source;
        if (source == InvoiceSourceType.PLATFORM_SUBSCRIPTION) { store.Invoice.PayeeType = PayeeType.PLATFORM; store.Invoice.PayeeId = null; store.Invoice.PayerType = PayerType.TENANT; store.Invoice.PayerId = store.Invoice.TenantId; }
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, "SYSTEM", role == "SUPER_ADMIN" ? "PLATFORM" : "TENANT", role == "SUPER_ADMIN" ? null : store.Invoice.TenantId));
        var payments = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var invoices = new BizConnect.BillingPayment.Application.Invoices.InvoiceService(store, actor, new(), TimeProvider.System, payments);
        payos.QueryStatus = "PENDING";
        var result = await invoices.ActAsync(store.Invoice.TenantId, store.Invoice.InvoiceId, InvoiceStatus.VOID, new() { Version = 0 }, default);
        Assert.Equal(InvoiceStatus.VOID, result.Status); Assert.Equal("CANCELLED", store.Intent!.ProviderStatus);
        Assert.Equal(1, payos.Cancels); Assert.Single(store.Histories); Assert.Single(store.Outgoing);
        Assert.Equal(source == InvoiceSourceType.PLATFORM_SUBSCRIPTION ? "Nền tảng hủy hóa đơn chưa thanh toán." : "Hiệp hội hủy hóa đơn chưa thanh toán.", Assert.Single(store.Histories).Reason);
    }
    [Theory]
    [InlineData(InvoiceSourceType.PLATFORM_SUBSCRIPTION, "ASSOCIATION_ADMIN")]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE, "SUPER_ADMIN")]
    [InlineData(InvoiceSourceType.EVENT_FEE, "SUPER_ADMIN")]
    [InlineData(InvoiceSourceType.MEMBERSHIP_FEE, "BUSINESS_OWNER")]
    public async Task ReadOrPayerAccessDoesNotGrantReceiverCancellation(InvoiceSourceType source, string role)
    {
        var (store, payos, _) = await MembershipCheckout(); store.Invoice.SourceType = source;
        if (source == InvoiceSourceType.PLATFORM_SUBSCRIPTION) { store.Invoice.PayeeType = PayeeType.PLATFORM; store.Invoice.PayeeId = null; }
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, "SYSTEM", role == "SUPER_ADMIN" ? "PLATFORM" : role == "BUSINESS_OWNER" ? "COMPANY" : "TENANT", role == "SUPER_ADMIN" ? null : role == "BUSINESS_OWNER" ? store.Invoice.PayerId : store.Invoice.TenantId));
        var payments = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var invoices = new BizConnect.BillingPayment.Application.Invoices.InvoiceService(store, actor, new(), TimeProvider.System, payments);
        var error = await Assert.ThrowsAsync<BillingException>(() => invoices.ActAsync(store.Invoice.TenantId, store.Invoice.InvoiceId, InvoiceStatus.VOID, new() { Version = 0 }, default));
        Assert.Equal("INVOICE_RECEIVER_REQUIRED", error.Code); Assert.Equal(0, payos.Cancels); Assert.Empty(store.Outgoing);
    }
    [Theory]
    [InlineData("UNDERPAID", 1)]
    [InlineData("PAID", 50000)]
    [InlineData(null, 0)]
    public async Task ReceiverCannotCancelReceivedMoneyOrUnverifiedProviderOutcome(string? state, long received)
    {
        var (store, payos, _) = await MembershipCheckout();
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", store.Invoice.TenantId));
        var payments = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var invoices = new BizConnect.BillingPayment.Application.Invoices.InvoiceService(store, actor, new(), TimeProvider.System, payments);
        payos.QueryStatus = state; payos.AmountPaid = received;
        await Assert.ThrowsAsync<BillingException>(() => invoices.ActAsync(store.Invoice.TenantId, store.Invoice.InvoiceId, InvoiceStatus.VOID, new() { Version = 0 }, default));
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Equal(0, payos.Cancels); Assert.Empty(store.Outgoing);
    }
    [Fact]
    public async Task SameMerchantNeverLetsAnotherAssociationReadOrCancelTheInvoice()
    {
        var (store, payos, _) = await MembershipCheckout();
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", Guid.NewGuid()));
        var payments = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var invoices = new BizConnect.BillingPayment.Application.Invoices.InvoiceService(store, actor, new(), TimeProvider.System, payments);
        var denied = await Assert.ThrowsAsync<BillingException>(() => invoices.GetAsync(store.Invoice.InvoiceId, null, default));
        Assert.Equal(404, denied.Status);
        var cancellation = await Assert.ThrowsAsync<BillingException>(() => invoices.ActAsync(store.Invoice.TenantId, store.Invoice.InvoiceId, InvoiceStatus.VOID, new() { Version = 0 }, default));
        Assert.Equal("INVOICE_RECEIVER_REQUIRED", cancellation.Code); Assert.Equal(0, payos.Cancels);
    }
    [Fact]
    public async Task ReceiverCannotVoidWhenMoneyArrivesDuringProviderCancellation()
    {
        var (store, payos, _) = await MembershipCheckout();
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "ASSOCIATION_ADMIN", "SYSTEM", "TENANT", store.Invoice.TenantId));
        var payments = new PaymentService(store, actor, payos, payos, TimeProvider.System, activity: store);
        var invoices = new BizConnect.BillingPayment.Application.Invoices.InvoiceService(store, actor, new(), TimeProvider.System, payments);
        payos.QueryStatus = "PENDING"; payos.PaidOnCancellation = 1;
        await Assert.ThrowsAsync<BillingException>(() => invoices.ActAsync(store.Invoice.TenantId, store.Invoice.InvoiceId, InvoiceStatus.VOID, new() { Version = 0 }, default));
        Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status); Assert.Empty(store.Outgoing);
    }
    private sealed class Credentials(MerchantCredential credential) : IMerchantCredentialSource
    {
        public Task<MerchantCredential?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult<MerchantCredential?>(id == credential.MerchantCredentialId ? credential : null);
        public Task<MerchantCredential?> CurrentPlatformAsync(PaymentProvider provider, CancellationToken ct) => Task.FromResult<MerchantCredential?>(credential);
        public Task<PayOsCredentials?> PayOsAsync(string reference, CancellationToken ct) => throw new NotImplementedException();
    }
    private sealed class PayOs : IPayOsClient, IPayOsRuntime
    {
        public PayOsOrder? Order { get; private set; }
        public PayOsDestination? Destination { get; private set; }
        public int Creates { get; private set; }
        public int Cancels { get; private set; }
        public Dictionary<long, PayOsPaymentState> States { get; } = [];
        public string? QueryStatus { get; set; }
        public string? QueryError { get; set; }
        public string? CreateError { get; set; }
        public long AmountPaid { get; set; }
        public DateTimeOffset? PaidAt { get; set; }
        public long PaidOnCancellation { get; set; }
        public string PlatformClient { get; set; } = "test-client";
        public string PlatformReference { get; set; } = "secret://test/payos";
        public Task<PayOsDestination> PlatformAsync(CancellationToken ct) => DestinationAsync(PlatformClient, PlatformReference, ct);
        public Task<PayOsDestination> DestinationAsync(string clientId, string reference, CancellationToken ct) => Task.FromResult(new PayOsDestination(clientId, reference, new("https://api-merchant.payos.vn/"), new("https://web.example/payment/return"), new("https://web.example/payment/cancel")));
        public Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct) { Creates++; Order = order; Destination = destination;
            if (CreateError is not null) throw new BillingException(502, CreateError);
            return Task.FromResult(new PayOsCreateResult(true,"https://pay.payos.vn/web/test")); }
        public Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct) { Destination = destination;
            if (QueryError is not null) throw new BillingException(502, QueryError);
            if (States.TryGetValue(orderCode, out var state)) return Task.FromResult(state);
            if (QueryStatus is null) throw new BillingException(503,"CONTROLLED_QUERY");
            return Task.FromResult(new PayOsPaymentState(orderCode, Order!.Amount, AmountPaid, QueryStatus, "ref", PaidAt, "https://pay.payos.vn/web/recovered")); }
        public Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
        { Cancels++; QueryStatus = "CANCELLED"; AmountPaid = PaidOnCancellation; return QueryAsync(destination, orderCode, ct); }
        public Task<bool> VerifyWebhookAsync(PayOsDestination destination, JsonElement data, string signature, CancellationToken ct) => throw new NotImplementedException();
    }
    [Theory]
    [InlineData(InvoiceStatus.ISSUED, 50000)]
    [InlineData(InvoiceStatus.PAID, 0)]
    [InlineData(InvoiceStatus.VOID, 0)]
    public async Task CheckoutSummaryUsesInvoiceAmountsWithoutCreatingProviderOrders(InvoiceStatus status, decimal remaining)
    {
        var store = new Store();
        store.Invoice.Status = status;
        store.Invoice.PaidAmount = status == InvoiceStatus.PAID ? 50000 : 0;
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", store.Invoice.PayerId));
        var payos = new PayOs();
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System);
        var summary = await service.CheckoutSummaryAsync(store.Invoice.InvoiceId, default);
        Assert.Equal(remaining, summary.RemainingAmount);
        Assert.Equal(50000, summary.TotalAmount);
        Assert.Equal(status, summary.Status);
        Assert.Null(store.Intent);
    }

    [Theory]
    [InlineData("BUSINESS_OWNER", "COMPANY")]
    [InlineData("ASSOCIATION_ADMIN", "TENANT")]
    public async Task CheckoutSummaryRejectsOtherCompanyOrAssociation(string role, string scope)
    {
        var store = new Store();
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), role, "SYSTEM", scope, Guid.NewGuid()));
        var payos = new PayOs();
        var service = new PaymentService(store, actor, payos, payos, TimeProvider.System);
        var error = await Assert.ThrowsAsync<BillingException>(() => service.CheckoutSummaryAsync(store.Invoice.InvoiceId, default));
        Assert.Equal("PAYMENT_SCOPE_FORBIDDEN", error.Code);
        Assert.Null(store.Intent);
    }

    private sealed class Store : IPaymentStore, IPaymentActivityGuard, BizConnect.BillingPayment.Application.Invoices.IInvoiceStore
    {
        public Task<T> InSourceTransactionAsync<T>(InvoiceSourceType type, Guid source, Guid tenant, Func<Task<T>> action, CancellationToken ct) => action();
        public async Task<T> InInvoiceTransactionAsync<T>(Guid id, Func<Task<T>> action, CancellationToken ct)
        {
            var status = Invoice.Status; var updated = Invoice.UpdatedAt;
            try { return await action(); }
            catch { Invoice.Status = status; Invoice.UpdatedAt = updated; throw; }
        }
        public Task<IReadOnlyList<Invoice>> BySourceAsync(InvoiceSourceType type, Guid source, Guid? tenant, CancellationToken ct) => Task.FromResult<IReadOnlyList<Invoice>>(
            Invoice.SourceType == type && Invoice.SourceId == source && (tenant is null || Invoice.TenantId == tenant) ? [Invoice] : []);
        public Task<Invoice?> ByIdAsync(Guid id, Guid? tenant, CancellationToken ct) => Task.FromResult<Invoice?>(Invoice.InvoiceId == id && (tenant is null || Invoice.TenantId == tenant) ? Invoice : null);
        public Task<BizConnect.BillingPayment.Application.Configuration.Page<Invoice>> ListAsync(BizConnect.BillingPayment.Application.Invoices.InvoiceQuery query, Guid? tenant, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<InvoiceLine>> LinesAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceLine>>([]);
        public Task<IReadOnlyList<InvoiceStatusHistory>> HistoryAsync(Guid id, CancellationToken ct) => Task.FromResult<IReadOnlyList<InvoiceStatusHistory>>(Histories);
        public Task<IReadOnlyList<ChargeRule>> EffectiveMembershipRulesAsync(Guid tenant, Guid package, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ChargeRule>> EffectiveEventRulesAsync(Guid tenant, Guid e, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public void AddInvoice(Invoice invoice, IReadOnlyList<InvoiceLine> lines, InvoiceStatusHistory history) => throw new NotSupportedException();
        public void AddHistory(InvoiceStatusHistory history) => Histories.Add(history);
        public void AddEvent(OutboxMessage message) => Outgoing.Add(message);
        public Invoice Invoice { get; } = new() { InvoiceId = Guid.NewGuid(), SourceType = InvoiceSourceType.EVENT_FEE, SourceId = Guid.NewGuid(), TenantId = Guid.NewGuid(), PayerId = Guid.NewGuid(), PayerType = PayerType.COMPANY, PayeeType = PayeeType.TENANT, TotalAmount = 50000, Status = InvoiceStatus.ISSUED };
        public PaymentChannel? Channel { get; set; } = new() { PaymentChannelId = Guid.NewGuid(), Code = "PAYOS", ProviderCode = PaymentProvider.PAYOS, Status = ActiveStatus.ACTIVE };
        public PaymentIntent? Intent { get; private set; }
        public List<PaymentIntent> OtherIntents { get; } = [];
        public List<InvoiceStatusHistory> Histories { get; } = [];
        public List<OutboxMessage> Outgoing { get; } = [];
        public List<Receipt> Receipts { get; } = [];
        public Task<Receipt?> ReceiptByTransactionAsync(Guid id, CancellationToken ct) => Task.FromResult(Receipts.SingleOrDefault(x => x.PaymentTransactionId == id));
        public void AddReceipt(Receipt receipt) => Receipts.Add(receipt);
        public List<PaymentTransaction> Transactions { get; } = [];
        public List<PaymentAllocation> Allocations { get; } = [];
        public bool ForbidPlatformLookup { get; set; }
        public bool HasTenantDefault { get; set; } = true;
        public bool Held { get; set; }
        public Task EnsureAsync(Invoice invoice, CancellationToken ct)
        {
            BillingActor.Require(!Held, 409, "PAYER_ON_HOLD");
            return Task.CompletedTask;
        }
        public TenantPaymentConfiguration? OverrideConfiguration { get; set; }
        public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => action();
        public Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Invoice>>(tenant == Invoice.TenantId && registrations.Contains(Invoice.SourceId) ? [Invoice] : []);
        public Task<IReadOnlyList<PaymentIntent>> InvoiceIntentsAsync(Guid invoice, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PaymentIntent>>(Intent is null ? OtherIntents : [Intent, .. OtherIntents]);
        public Task LockInvoiceAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task LockProviderTransactionAsync(string id, CancellationToken ct) => Task.CompletedTask;
        public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) => Task.FromResult<Invoice?>(Invoice);
        public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Intent?.ClientRequestId ? Intent : null);
        public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct) => Task.FromResult(Intent);
        public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentChannel?> ChannelAsync(CancellationToken ct) => ForbidPlatformLookup ? throw new InvalidOperationException("Tenant payments cannot use the platform selection.") : Task.FromResult(Channel);
        public Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Channel);
        public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct) => Task.FromResult(id == OverrideConfiguration?.TenantPaymentConfigurationId ? OverrideConfiguration : null);
        public Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult<TenantPaymentConfiguration?>(OverrideConfiguration ??= (HasTenantDefault ? new() { TenantPaymentConfigurationId = Guid.NewGuid(), TenantId = tenant, PaymentChannelId = Channel!.PaymentChannelId, DestinationType = DestinationType.MERCHANT_ACCOUNT, DestinationReference = "test-client", SecretReference = "secret://test/payos", IsDefault = true, Status = ActiveStatus.ACTIVE } : null));
        public Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct) => Task.FromResult(Transactions.SingleOrDefault(t => t.ProviderTransactionId == providerId));
        public Task<PaymentWebhookEvent?> WebhookAsync(PaymentProvider provider, string eventId, CancellationToken ct) => throw new NotImplementedException();
        public Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct) => Task.FromResult(Allocations.Where(a => a.InvoiceId == invoice).Sum(a => a.AllocatedAmount));
        public void AddIntent(PaymentIntent intent) { Intent = intent; }
        public void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation) { Transactions.Add(transaction); Allocations.Add(allocation); }
        public void AddWebhook(PaymentWebhookEvent webhook) { }
        public void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing) { Histories.Add(history); Outgoing.Add(outgoing); }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

}
