using BizConnect.BillingPayment.Application;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Features.PayOsWebhook.Commands.Webhook;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class DependencyInjectionTests
{
    private sealed class StubPaymentStore : IPaymentStore
    {
        public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<Invoice>> EventFeeInvoicesAsync(Guid tenant, IReadOnlyList<Guid> registrations, CancellationToken ct) => throw new NotImplementedException();
        public Task<IReadOnlyList<PaymentIntent>> InvoiceIntentsAsync(Guid invoice, CancellationToken ct) => throw new NotImplementedException();
        public Task LockInvoiceAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task LockProviderTransactionAsync(string id, CancellationToken ct) => throw new NotImplementedException();
        public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentChannel?> ChannelAsync(CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentChannel?> ChannelByIdAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<TenantPaymentConfiguration?> DefaultForTenantAsync(Guid tenant, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentWebhookEvent?> WebhookAsync(PaymentProvider provider, string eventId, CancellationToken ct) => throw new NotImplementedException();
        public Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> PayerHeldAsync(Guid tenant, Guid company, CancellationToken ct) => throw new NotImplementedException();
        public Task<Receipt?> ReceiptByTransactionAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public void AddReceipt(Receipt receipt) { }
        public void AddIntent(PaymentIntent intent) { }
        public void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation) { }
        public void AddWebhook(PaymentWebhookEvent webhook) { }
        public void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing) { }
        public Task SaveAsync(CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class StubPayOsRuntime : IPayOsRuntime
    {
        public Task<PayOsDestination> DestinationAsync(string clientId, string reference, CancellationToken ct) => throw new NotImplementedException();
        public Task<PayOsDestination> PlatformAsync(CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class StubPayOsClient : IPayOsClient
    {
        public Task<PayOsCreateResult> CreateAsync(PayOsDestination destination, PayOsOrder order, CancellationToken ct) => throw new NotImplementedException();
        public Task<PayOsPaymentState> QueryAsync(PayOsDestination destination, long orderCode, CancellationToken ct) => throw new NotImplementedException();
        public Task<PayOsPaymentState> CancelAsync(PayOsDestination destination, long orderCode, CancellationToken ct) => throw new NotImplementedException();
        public Task<bool> VerifyWebhookAsync(PayOsDestination destination, System.Text.Json.JsonElement data, string signature, CancellationToken ct) => throw new NotImplementedException();
    }

    /* Named assertion step retained by RiskWorkflows.cs. */
    public async Task AddApplication_PreservesExistingRegistrations()
    {
        IServiceCollection services = new ServiceCollection();
        var existing = ServiceDescriptor.Singleton(typeof(object), new object());
        services.Add(existing);

        var result = services.AddApplication();

        Assert.Same(services, result);
        Assert.Contains(existing, services);

        // MediatR smoke test: verify resolution and command dispatch
        services.AddSingleton<ITenantActivityGuard>(new BizConnect.BillingPayment.Testing.ActivePaymentActivity());
        services.AddSingleton<IPaymentStore>(new StubPaymentStore());
        services.AddSingleton<IPayOsRuntime>(new StubPayOsRuntime());
        services.AddSingleton<IPayOsClient>(new StubPayOsClient());

        var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();
        Assert.NotNull(mediator);

        var command = new WebhookCommand(System.Text.Json.JsonSerializer.SerializeToElement(new { orderCode = 0 }), "");
        var ex = await Assert.ThrowsAsync<BillingException>(() => mediator.Send(command));
        Assert.Equal("INVALID_PAYOS_WEBHOOK", ex.Code);
    }
}
