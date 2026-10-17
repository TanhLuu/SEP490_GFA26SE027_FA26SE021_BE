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
        store.Invoice.PaidAmount = 1; store.Invoice.Status = InvoiceStatus.PARTIALLY_PAID;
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
        Assert.Equal((decimal)paid, refreshed.ProviderAmountPaid); Assert.Equal(InvoiceStatus.ISSUED, store.Invoice.Status);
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
        public string? QueryStatus { get; set; }
        public long AmountPaid { get; set; }
        public long PaidOnCancellation { get; set; }
        public string PlatformClient { get; set; } = "test-client";
        public string PlatformReference { get; set; } = "secret://test/payos";
        public Task<PayOsDestination> PlatformAsync(CancellationToken ct) => DestinationAsync(PlatformClient, PlatformReference, ct);
        public Task<PayOsDestination> DestinationAsync(string clientId, string reference, CancellationToken ct) => Task.FromResult(new PayOsDestination(clientId, reference, new("https://api-merchant.payos.vn/"), new("https://web.example/payment/return"), new("https://web.example/payment/cancel")));
        public Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct) { Creates++; Order = order; Destination = destination; return Task.FromResult(new PayOsCreateResult(true,"https://pay.payos.vn/web/test")); }
        public Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct) { Destination = destination;
            if (QueryStatus is null) throw new BillingException(503,"CONTROLLED_QUERY");
            return Task.FromResult(new PayOsPaymentState(orderCode, Order!.Amount, AmountPaid, QueryStatus, "ref", null, "https://pay.payos.vn/web/recovered")); }
        public Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct)
        { Cancels++; QueryStatus = "CANCELLED"; AmountPaid = PaidOnCancellation; return QueryAsync(destination, orderCode, ct); }
        public Task<bool> VerifyWebhookAsync(PayOsDestination destination, JsonElement data, string signature, CancellationToken ct) => throw new NotImplementedException();
    }
    private sealed class Store : IPaymentStore, IPaymentActivityGuard
    {
        public Invoice Invoice { get; } = new() { InvoiceId = Guid.NewGuid(), SourceType = InvoiceSourceType.EVENT_FEE, SourceId = Guid.NewGuid(), TenantId = Guid.NewGuid(), PayerId = Guid.NewGuid(), PayerType = PayerType.COMPANY, PayeeType = PayeeType.TENANT, TotalAmount = 50000, Status = InvoiceStatus.ISSUED };
        public PaymentChannel? Channel { get; set; } = new() { PaymentChannelId = Guid.NewGuid(), Code = "PAYOS", ProviderCode = PaymentProvider.PAYOS, Status = ActiveStatus.ACTIVE };
        public PaymentIntent? Intent { get; private set; }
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
            Task.FromResult<IReadOnlyList<PaymentIntent>>(Intent is null ? [] : [Intent]);
        public Task LockInvoiceAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
        public Task LockProviderTransactionAsync(string id, CancellationToken ct) => throw new NotImplementedException();
        public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) => Task.FromResult<Invoice?>(Invoice);
        public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct) => Task.FromResult(id == Intent?.ClientRequestId ? Intent : null);
        public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct) => Task.FromResult(Intent);
        public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentChannel?> ChannelAsync(CancellationToken ct) => ForbidPlatformLookup ? throw new InvalidOperationException("Tenant payments cannot use the platform selection.") : Task.FromResult(Channel);
        public Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Channel);
        public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct) => Task.FromResult(id == OverrideConfiguration?.TenantPaymentConfigurationId ? OverrideConfiguration : null);
        public Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult<TenantPaymentConfiguration?>(OverrideConfiguration ??= (HasTenantDefault ? new() { TenantPaymentConfigurationId = Guid.NewGuid(), TenantId = tenant, PaymentChannelId = Channel!.PaymentChannelId, DestinationType = DestinationType.MERCHANT_ACCOUNT, DestinationReference = "test-client", SecretReference = "secret://test/payos", IsDefault = true, Status = ActiveStatus.ACTIVE } : null));
        public Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentWebhookEvent?> WebhookAsync(PaymentProvider provider, string eventId, CancellationToken ct) => throw new NotImplementedException();
        public Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct) => throw new NotImplementedException();
        public void AddIntent(PaymentIntent intent) { Intent = intent; }
        public void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation) { }
        public void AddWebhook(PaymentWebhookEvent webhook) { }
        public void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing) { }
        public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    }

}
