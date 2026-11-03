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
    public List<(HttpMethod Method, string Path, Guid Tenant, string Scopes, object? Body)> BillingCalls { get; } = [];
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
    public Task<JsonElement> SendAsync(HttpMethod method, string path, Guid tenant, string scopes, object? body, CancellationToken ct)
    {
        BillingCalls.Add((method, path, tenant, scopes, body));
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
