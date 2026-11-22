using System.Text.Json;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeIntegrationTransport : IBillingInboxTransport, IBillingInboxRecovery, IOutboxDispatcher, IInvoiceOutboxTransport, ISubscriptionBillingClient, ISubscriptionInvoiceSynchronization
{
    public Exception? Failure { get; set; }
    public List<string> Processed { get; } = [];
    public List<string> Retried { get; } = [];
    public int Recoveries { get; private set; }
    public int Dispatches { get; private set; }
    public List<(string Operation, Guid Subscription, Guid Tenant, InitialPaymentRequest? Request, Guid? Intent)> BillingCalls { get; } = [];
    public List<(Guid Tenant, Guid Subscription, Guid? Invoice)> Synchronizations { get; } = [];
    public OutboxDispatchResult DispatchResult { get; set; } = new(3, 2, 1);
    public JsonElement BillingResult { get; set; } = JsonSerializer.SerializeToElement(new { invoiceId = "invoice-1" });
    public Task ProcessAsync(string payload, CancellationToken ct)
    {
        Processed.Add(payload);
        if (Failure is not null) throw Failure;
        return Task.CompletedTask;
    }
    public Task RecordRetryAsync(string payload, CancellationToken ct) { Retried.Add(payload); return Task.CompletedTask; }
    public Task RecoverAsync(CancellationToken ct) { Recoveries++; return Task.CompletedTask; }
    public Task<OutboxDispatchResult> DispatchDueAsync(CancellationToken ct) { Dispatches++; return Task.FromResult(DispatchResult); }
    Task<int> IInvoiceOutboxTransport.DispatchDueAsync(CancellationToken ct) { Dispatches++; return Task.FromResult(2); }
    public Task<JsonElement> GetInvoiceAsync(Guid tenant, Guid subscription, CancellationToken ct) =>
        BillingAsync("GET_INVOICE", tenant, subscription);
    public Task<JsonElement> CreatePaymentAsync(Guid tenant, Guid subscription, InitialPaymentRequest request, CancellationToken ct) =>
        BillingAsync("CREATE_PAYMENT", tenant, subscription, request);
    public Task<JsonElement> RefreshPaymentAsync(Guid tenant, Guid subscription, Guid intent, CancellationToken ct) =>
        BillingAsync("REFRESH_PAYMENT", tenant, subscription, intent: intent);
    private Task<JsonElement> BillingAsync(string operation, Guid tenant, Guid subscription, InitialPaymentRequest? request = null, Guid? intent = null)
    {
        BillingCalls.Add((operation, subscription, tenant, request, intent));
        if (Failure is not null) throw Failure;
        return Task.FromResult(BillingResult);
    }
    public Task SynchronizeAsync(Guid tenant, Guid subscription, Guid? invoice, CancellationToken ct) { Synchronizations.Add((tenant, subscription, invoice)); return Task.CompletedTask; }
}

public sealed class FakeStorageProvisioner : ITenantStorageProvisioner
{
    public Exception? Failure { get; set; }
    public List<Guid> Ensured { get; } = [];
    public List<Guid> Inspected { get; } = [];
    public IReadOnlyList<TenantStorageServiceStatus> Result { get; set; } = [new("company-membership", "READY", null)];
    public Task EnsureReadyAsync(Guid tenant, CancellationToken ct) { Ensured.Add(tenant); if (Failure is not null) throw Failure; return Task.CompletedTask; }
    public Task<IReadOnlyList<TenantStorageServiceStatus>> StatusAsync(Guid tenant, CancellationToken ct) { Inspected.Add(tenant); return Task.FromResult(Result); }
}
