using BizConnect.BillingPayment.Application.Features.MerchantConfiguration;
using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Application.Features.Payments;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using BizConnect.BillingPayment.Application.Features.PaymentAdministration;
using BizConnect.BillingPayment.Application.Features.FinanceWorkspace;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.FinancialLifecycle;
using BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations;
using BizConnect.BillingPayment.Application.Features.PaymentChannels;
using BizConnect.BillingPayment.Application.Features.ChargeRules;
using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using static BizConnect.BillingPayment.Application.Common.BillingActor;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.BillingPayment.UnitTests;
// Test-only compatibility adapters keep every Report5 assertion unchanged while executing production handlers.
internal sealed class BillingTestMediator
{
    internal object? [] Values { get; }

    private readonly IMediator mediator;
    public BillingTestMediator(params object? [] values)
    {
        Values = values.SelectMany(v => v is IBillingTestAdapter adapter ? adapter.Values : new[] { v }).ToArray();
        var services = new ServiceCollection();
        foreach (var value in Values.Where(v => v is not null))
        {
            services.AddSingleton(value!.GetType(), value);
            foreach (var port in value.GetType().GetInterfaces())
                services.AddSingleton(port, value);
            if (value is TimeProvider clock)
                services.AddSingleton<TimeProvider>(clock);
        }

        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(BizConnect.BillingPayment.Application.DependencyInjection).Assembly));
        mediator = services.BuildServiceProvider().GetRequiredService<IMediator>();
    }

    public Task<T> Send<T>(IRequest<T> request, CancellationToken ct) => mediator.Send(request, ct);
}

internal interface IBillingTestAdapter
{
    object? [] Values { get; }
}

internal sealed class BillingConfigurationService(IBillingConfigurationStore store, IBillingActor actor, TimeProvider clock, IMerchantReadiness? readiness = null) : IBillingTestAdapter
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(store, actor, clock, readiness);
    public object? [] Values => Context.Values;

    public Task<ChargeRuleView> CreateRuleAsync(ChargeRuleCreate input, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Create.CreateCommand(input), ct);
    public Task<ChargeRuleView> GetRuleAsync(Guid tenantId, Guid id, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.Get.GetQuery(tenantId, id), ct);
    public Task<Page<ChargeRuleView>> RulesAsync(Guid tenantId, ChargeType? type, Guid? source, ActiveStatus? status, DateTimeOffset? effectiveAt, int page, int size, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.ChargeRules.Queries.List.ListQuery(tenantId, type, source, status, effectiveAt, page, size), ct);
    public Task<ChargeRuleView> UpdateRuleAsync(Guid tenantId, Guid id, ChargeRuleUpdate input, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Update.UpdateCommand(tenantId, id, input), ct);
    public Task<ChargeRuleView> RuleStatusAsync(Guid tenantId, Guid id, bool active, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.ChargeRules.Commands.Activate.ActivateCommand(tenantId, id, active), ct);
    public Task<PaymentChannelView> ChannelAsync(CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.Get.GetQuery(), ct);
    public Task<IReadOnlyList<PaymentChannelView>> AvailableChannelsAsync(Guid tenantId, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.PaymentChannels.Queries.Available.AvailableQuery(tenantId), ct);
    public Task<TenantConfigurationView> CreateConfigurationAsync(TenantConfigurationCreate input, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Create.CreateCommand(input), ct);
    public Task<TenantConfigurationView> GetConfigurationAsync(Guid tenantId, Guid id, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.Get.GetQuery(tenantId, id), ct);
    public Task<Page<TenantConfigurationView>> ConfigurationsAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Queries.List.ListQuery(tenantId, status, page, size), ct);
    public Task<TenantConfigurationView> UpdateConfigurationAsync(Guid tenantId, Guid id, TenantConfigurationUpdate input, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Update.UpdateCommand(tenantId, id, input), ct);
    public Task<TenantConfigurationView> ConfigurationStatusAsync(Guid tenantId, Guid id, bool active, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Activate.ActivateCommand(tenantId, id, active), ct);
    public Task<TenantConfigurationView> DefaultAsync(Guid tenantId, Guid id, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.TenantPaymentConfigurations.Commands.Default.DefaultCommand(tenantId, id), ct);
}

internal sealed class FinanceWorkspaceService(IBillingActor actor, IFinanceWorkspaceStore store) : IBillingTestAdapter
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(actor, store);
    public object? [] Values => Context.Values;

    public Task<FinanceInvoicePage> ListAsync(FinanceInvoiceQuery query, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceList.FinanceWorkspaceListQuery(query), ct);
    public Task<FinanceInvoiceDetail> DetailAsync(Guid id, int attemptPage, int transactionPage, int pageSize, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.FinanceWorkspace.Queries.FinanceWorkspaceDetail.FinanceWorkspaceDetailQuery(id, attemptPage, transactionPage, pageSize), ct);
    public static decimal Remaining(Invoice invoice) => FinanceWorkspaceRules.Remaining(invoice);
    // This is action availability, not permission to bypass PayOS closure or invoice version checks.
    public static bool CanCancel(Invoice invoice) => FinanceWorkspaceRules.CanCancel(invoice);
}

internal sealed class FinancialHistoryService(IFinancialStore store, IBillingActor actor) : IBillingTestAdapter
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(store, actor);
    public object? [] Values => Context.Values;

    public Task<Page<TransactionView>> GetAsync(Guid invoiceId, int pageNumber, int pageSize, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Transactions.TransactionsQuery(invoiceId, pageNumber, pageSize), ct);
    public Task<IReadOnlyList<PaymentAttemptView>> AttemptsAsync(Guid invoiceId, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.PaymentAttempts.PaymentAttemptsQuery(invoiceId), ct);
}

internal sealed class PaymentAdministrationService(IBillingActor actor, IPaymentAdministrationStore store, TimeProvider clock) : IBillingTestAdapter
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(actor, store, clock);
    public object? [] Values => Context.Values;

    public Task<Page<TransactionLogRow>> TransactionsAsync(PaymentReportQuery query, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.PaymentAdministration.Queries.PaymentAdministrationTransactions.PaymentAdministrationTransactionsQuery(query), ct);
}

internal sealed class ReceiptService(IFinancialStore store, IPaymentStore payments, IBillingActor actor, TimeProvider clock) : IBillingTestAdapter
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(store, payments, actor, clock);
    public object? [] Values => Context.Values;

    public Task<ReceiptView> IssueAutomaticallyAsync(Guid invoiceId, Guid transactionId, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Receipts.Commands.ReceiptIssueAutomatically.ReceiptIssueAutomaticallyCommand(invoiceId, transactionId), ct);
    public Task<ReceiptView> GetAsync(Guid id, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipt.ReceiptQuery(id), ct);
    public Task<IReadOnlyList<ReceiptView>> ListAsync(Guid invoiceId, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.FinancialLifecycle.Queries.Receipts.ReceiptsQuery(invoiceId), ct);
}

internal sealed class EventFeeInvoiceService(IInvoiceStore store, BillingServiceActor caller, TimeProvider clock) : IBillingTestAdapter
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(store, caller, clock);
    public object? [] Values => Context.Values;

    public Task<EventFeeConfigurationV1> ConfigurationAsync(Guid tenant, Guid eventId, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Queries.EventFeeConfiguration.EventFeeConfigurationQuery(tenant, eventId), ct);
    public Task<MembershipFeeInvoiceOutcome> CreateAsync(EventFeeInvoiceRequestV1 request, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Commands.CreateEventFeeInvoice.CreateEventFeeInvoiceCommand(request), ct);
    public Task<InvoiceResultV1> BySourceAsync(Guid registration, Guid tenant, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Queries.EventFeeInvoiceBySource.EventFeeInvoiceBySourceQuery(registration, tenant), ct);
}

internal sealed class InvoiceService(IInvoiceStore store, IBillingActor actor, BillingServiceActor serviceActor, TimeProvider clock, PaymentService? payments = null) : IBillingTestAdapter
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(store, actor, serviceActor, clock, payments);
    public object? [] Values => Context.Values;

    public static InvoiceResultV1 View(Invoice invoice) => InvoiceUseCaseRules.View(invoice);
    public Task<MembershipFeeInvoiceOutcome> CreateMembershipAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create.CreateCommand(request), ct);
    public Task<MembershipFeeInvoiceOutcome> CreatePlatformAsync(PlatformSubscriptionInvoiceRequestV1 request, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create.CreateCommand(request), ct);
    public Task<InvoiceDetail> PlatformSourceAsync(Guid source, Guid tenant, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Queries.Get.GetQuery(source, tenant), ct);
    public Task<InvoiceDetail> ServiceSourceAsync(Guid source, Guid tenant, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Queries.BySource.BySourceQuery(source, tenant), ct);
    public Task<InvoiceDetail> GetAsync(Guid id, Guid? tenant, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Invoices.Queries.Get.GetQuery(id, tenant), ct);
    public Task<Page<InvoiceResultV1>> ListAsync(InvoiceQuery query, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Invoices.Queries.List.ListQuery(query), ct);
    public Task<InvoiceResultV1> ActAsync(Guid tenant, Guid id, InvoiceStatus target, InvoiceAction request, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Invoices.Commands.Issue.IssueCommand(tenant, id, target, request), ct);
}

internal sealed class PaymentDestinations(IPaymentStore store, IPayOsRuntime payOsRuntime, IMerchantCredentialSource merchants) : IBillingTestAdapter
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(store, payOsRuntime, merchants);
    public object? [] Values => Context.Values;

    public Task BindSnapshotAsync(PaymentIntent intent, string reference, TenantPaymentConfiguration? config, Guid? payee, PaymentProvider provider, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentDestinationBindSnapshot.PaymentDestinationBindSnapshotCommand(intent, reference, config, payee, provider), ct);
    public Task<PaymentProvider> ProviderAsync(PaymentIntent intent, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationProvider.PaymentDestinationProviderQuery(intent), ct);
    public Task<PayOsDestination> ResolveAsync(PaymentIntent intent, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.PaymentDestinationResolve.PaymentDestinationResolveQuery(intent), ct);
}

internal sealed class PaymentService(IPaymentStore store, IBillingActor actor, IPayOsRuntime payOsRuntime, IPayOsClient payOs, TimeProvider clock, PaymentDestinations destinations, IPaymentActivityGuard activity) : IBillingTestAdapter
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(store, actor, payOsRuntime, payOs, clock, destinations, activity);
    public object? [] Values => Context.Values;

    public Task ReconcileEventFeeAsync(Guid tenant, Guid registration, BillingServiceActor caller, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentReconcileEventFee.PaymentReconcileEventFeeCommand(tenant, registration, caller), ct);
    public Task CancelEventFeesAsync(Guid tenant, Guid operation, IReadOnlyList<Guid> registrations, BillingServiceActor caller, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCancelEventFees.PaymentCancelEventFeesCommand(tenant, operation, registrations, caller), ct);
    public Task<PaymentCancellationView> CancelPlatformAsync(Guid tenant, Guid subscription, Guid invoiceId, CancelPlatformPayment request, BillingServiceActor caller, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Cancel.CancelCommand(tenant, subscription, invoiceId, request), ct);
    public Task<PaymentCancellationView> CancelMembershipAsync(Guid tenant, Guid source, Guid company, Guid invoiceId, CancelPlatformPayment request, BillingServiceActor caller, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Cancel.CancelCommand(tenant, source, company, invoiceId, request), ct);
    public Task CloseReceivableInvoiceAsync(Invoice invoice, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentCloseReceivableInvoice.PaymentCloseReceivableInvoiceCommand(invoice), ct);
    public Task<PaymentLaunch> CreateAsync(Guid invoiceId, CreatePaymentIntent request, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.Create.CreateCommand(invoiceId, request), ct);
    public Task<InvoiceCheckoutSummary> CheckoutSummaryAsync(Guid invoiceId, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.CheckoutSummary.CheckoutSummaryQuery(invoiceId), ct);
    public Task<PaymentLaunch> CreatePlatformAsync(Guid tenant, Guid subscription, Guid invoiceId, CreatePaymentIntent request, BillingServiceActor caller, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.CreatePlatform.CreatePlatformCommand(tenant, subscription, invoiceId, request), ct);
    public Task<PaymentStatusView> GetAsync(Guid id, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Queries.Get.GetQuery(id), ct);
    public Task<PaymentIntentView> RefreshAsync(Guid id, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.Refresh.RefreshCommand(id), ct);
    public Task<PaymentIntentView> RefreshPlatformAsync(Guid tenant, Guid subscription, Guid invoiceId, Guid id, BillingServiceActor caller, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Refresh.RefreshCommand(tenant, subscription, invoiceId, id), ct);
    public Task SynchronizeKnownAsync(Guid id, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.Payments.Commands.PaymentSynchronizeKnown.PaymentSynchronizeKnownCommand(id), ct);
    public Task PayOsWebhookAsync(JsonElement data, string signature, CancellationToken ct) => Context.Send(new BizConnect.BillingPayment.Application.Features.PayOsWebhook.Commands.Webhook.WebhookCommand(data, signature), ct);
}

internal sealed class MerchantConfigurationHandlers(IBillingActor actor, IMerchantStore store, IMerchantCipher cipher, TimeProvider clock, IWebhookRegistrar? webhooks = null)
{
    private BillingTestMediator? context;
    private BillingTestMediator Context => context ??= new(actor, store, cipher, clock, webhooks);

    public Task<MerchantConfigurationView> Handle(BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Queries.GetConfiguration.GetMerchantConfigurationQuery request, CancellationToken ct) => Context.Send(request, ct);
    public Task<MerchantConfigurationView> Handle(BizConnect.BillingPayment.Application.Features.MerchantConfiguration.Commands.SaveConfiguration.SaveMerchantConfigurationCommand request, CancellationToken ct) => Context.Send(request, ct);
}
