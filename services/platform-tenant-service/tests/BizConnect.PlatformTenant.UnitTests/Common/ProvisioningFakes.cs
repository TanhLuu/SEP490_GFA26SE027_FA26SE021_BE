using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Features.TenantProvisioning;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeActivation : ITenantActivationStore, IActivationSessionStore, IProvisioningMaintenanceStore
{
    public Tenant Row { get; set; } = TestData.Tenant(TenantStatus.PENDING);
    public List<InboxMessage> Inbox { get; private set; } = [];
    public List<object> Added { get; } = [];
    public bool LegalApproved { get; set; } = true;
    public bool PreparationComplete { get; set; } = true;
    public Guid? Administrator { get; set; } = TestData.AccountId;
    public Guid? ForeignSubscriptionOwner { get; set; }
    public int Saves { get; private set; }
    public int Clears { get; private set; }
    public Exception? SaveFailure { get; set; }
    public FakeActivation() => TestData.Term(Row, paid: false);
    public Task<InboxMessage?> InboxAsync(Guid id, bool tracking, CancellationToken ct) => Task.FromResult(Inbox.SingleOrDefault(m => m.EventId == id));
    public Task<Tenant?> TenantAsync(Guid id, bool locked, CancellationToken ct) => Task.FromResult<Tenant?>(Row.TenantId == id ? Row : null);
    public Task<Guid?> SubscriptionOwnerAsync(Guid id, CancellationToken ct) => Task.FromResult(Row.Subscriptions.Any(s => s.SubscriptionId == id) ? (Guid?)Row.TenantId : ForeignSubscriptionOwner);
    public Task<bool> LegalApprovedAsync(Guid id, CancellationToken ct) => Task.FromResult(Row.TenantId == id && LegalApproved);
    public Task<bool> PreparationCompletedAsync(Guid id, CancellationToken ct) => Task.FromResult(Row.TenantId == id && PreparationComplete);
    public Task<Guid?> AdministratorAsync(Guid id, CancellationToken ct) => Task.FromResult(Row.TenantId == id ? Administrator : null);
    public void Add(object row) { Added.Add(row); if (row is InboxMessage inbox) Inbox.Add(inbox); }
    public Task SaveAsync(CancellationToken ct) { if (SaveFailure is not null) throw SaveFailure; Saves++; return Task.CompletedTask; }
    public void Clear() => Clears++;
    public Task<Guid[]> ReadyAsync(CancellationToken ct) => Task.FromResult(Row.Status == TenantStatus.PROVISIONING && PreparationComplete ? new[] { Row.TenantId } : []);
    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, Func<Exception,Task<T>> concurrency, Func<Exception,Task<T>> update)
    {
        var options = new JsonSerializerOptions { ReferenceHandler = ReferenceHandler.Preserve };
        var tenant = JsonSerializer.Serialize(Row,options); var inbox = JsonSerializer.Serialize(Inbox,options);
        var count = Added.Count; var saves = Saves;
        try { return await work(); }
        catch { Row = JsonSerializer.Deserialize<Tenant>(tenant,options)!; Inbox = JsonSerializer.Deserialize<List<InboxMessage>>(inbox,options)!; Added.RemoveRange(count,Added.Count-count); Saves = saves; throw; }
    }
}
