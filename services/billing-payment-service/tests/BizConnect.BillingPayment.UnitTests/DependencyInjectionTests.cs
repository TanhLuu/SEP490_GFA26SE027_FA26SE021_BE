using BizConnect.BillingPayment.Application;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Application.Features.MoMoIpn.Commands.Ipn;
using BizConnect.BillingPayment.Application.Payments;
using BizConnect.BillingPayment.Domain.Entities;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class DependencyInjectionTests
{
    private sealed class StubPaymentStore : IPaymentStore
    {
        public Task<T> InRequestAsync<T>(Guid key, Func<Task<T>> action, CancellationToken ct) => throw new NotImplementedException();
        public Task LockInvoiceAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task LockProviderTransactionAsync(string id, CancellationToken ct) => throw new NotImplementedException();
        public Task<Invoice?> InvoiceAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentIntent?> ByRequestAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentIntent?> IntentAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentIntent?> ByOrderAsync(string order, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentChannel?> ChannelAsync(CancellationToken ct) => throw new NotImplementedException();
        public Task<TenantPaymentConfiguration?> ConfigurationAsync(Guid id, CancellationToken ct) => throw new NotImplementedException();
        public Task<TenantPaymentConfiguration?> DefaultAsync(Guid tenant, Guid channel, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentTransaction?> TransactionAsync(string providerId, CancellationToken ct) => throw new NotImplementedException();
        public Task<PaymentWebhookEvent?> WebhookAsync(string eventId, CancellationToken ct) => throw new NotImplementedException();
        public Task<decimal> AllocatedAsync(Guid invoice, CancellationToken ct) => throw new NotImplementedException();
        public void AddIntent(PaymentIntent intent) { }
        public void AddTransaction(PaymentTransaction transaction, PaymentAllocation allocation) { }
        public void AddWebhook(PaymentWebhookEvent webhook) { }
        public void AddTransition(InvoiceStatusHistory history, OutboxMessage outgoing) { }
        public Task SaveAsync(CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class StubMoMoRuntime : IMoMoRuntime
    {
        public Task<MoMoDestination> DestinationAsync(string merchant, string reference, CancellationToken ct) => throw new NotImplementedException();
        public Task<MoMoDestination> PlatformAsync(CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class StubMoMoPaymentClient : IMoMoPaymentClient
    {
        public Task<MoMoCreateResult> CreateAsync(MoMoDestination destination, MoMoOrder order, CancellationToken ct) => throw new NotImplementedException();
        public Task<MoMoVerifiedResult> QueryAsync(MoMoDestination destination, MoMoOrder order, CancellationToken ct, bool allowAmountMismatch = false) => throw new NotImplementedException();
        public Task<MoMoRefundResult> RefundAsync(MoMoDestination destination, MoMoRefundOrder order, CancellationToken ct) => throw new NotImplementedException();
        public Task<MoMoRefundResult> QueryRefundAsync(MoMoDestination destination, MoMoRefundOrder order, CancellationToken ct) => throw new NotImplementedException();
        public Task<MoMoVerifiedResult> VerifyIpnAsync(MoMoDestination destination, MoMoOrder order, MoMoIpn request, CancellationToken ct) => throw new NotImplementedException();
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
        services.AddSingleton<IPaymentStore>(new StubPaymentStore());
        services.AddSingleton<IMoMoRuntime>(new StubMoMoRuntime());
        services.AddSingleton<IMoMoPaymentClient>(new StubMoMoPaymentClient());

        var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<IMediator>();
        Assert.NotNull(mediator);

        var command = new IpnCommand(new MoMoIpn { OrderId = "" });
        var ex = await Assert.ThrowsAsync<BillingException>(() => mediator.Send(command));
        Assert.Equal("INVALID_MOMO_IPN", ex.Code);
    }
}
