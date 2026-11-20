using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.SubscriptionInvoices;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeOnboardingStore : IManagedTenantStore, IInitialPaymentStore, IAssociationRegistrationStore, ISubscriptionInvoiceCancellationStore
{
    public Tenant? Tenant { get; set; } = TestData.Tenant(TenantStatus.PENDING);
    public AssociationRegistration? Registration { get; set; }
    public PlanVersion? Version { get; set; } = TestData.Version();
    public List<object> Added { get; } = [];
    public int Saves { get; private set; }
    public int Locks { get; private set; }
    public bool LegalApproved { get; set; } = true;
    public FakeOnboardingStore() => Registration = TestData.Registration(Tenant!);
    public Task<AssociationRegistration?> RegistrationByTenantAsync(Guid id, CancellationToken ct) => Task.FromResult(Registration?.ApprovedTenantId == id ? Registration : null);
    public Task<AssociationRegistration?> RegistrationAsync(Guid id, bool locked, CancellationToken ct) => Task.FromResult(Registration?.AssociationRegistrationId == id ? Registration : null);
    public Task<AssociationRegistration?> RegistrationAsync(Guid id, Guid account, CancellationToken ct) => Task.FromResult(Registration?.AssociationRegistrationId == id && Registration.SubmittedByAccountId == account ? Registration : null);
    public Task<Tenant> LockTenantAsync(Guid id, CancellationToken ct) => Task.FromResult(Tenant?.TenantId == id ? Tenant : throw new InvalidOperationException("Tenant missing"));
    public Task<bool> LegalApprovedAsync(Guid id, CancellationToken ct) => Task.FromResult(LegalApproved);
    public Task<TenantSubscription?> InitialTermAsync(Guid id, CancellationToken ct) => InitialAsync(id, null, ct);
    public Task<TenantSubscription?> InitialAsync(Guid id, Guid? subscription, CancellationToken ct) => Task.FromResult(Tenant?.Subscriptions.Where(s => s.TenantId == id && s.Operation == SubscriptionOperation.INITIAL && (subscription is null || s.SubscriptionId == subscription)).OrderByDescending(s => s.CreatedAt).FirstOrDefault());
    public Task<TenantStatus> StatusAsync(Guid id, CancellationToken ct) => Task.FromResult(Tenant!.Status);
    public Task<PlanVersion?> VersionAsync(Guid id, CancellationToken ct) => Task.FromResult(Version?.PlanVersionId == id ? Version : null);
    public Task<T> InTransactionAsync<T>(Guid? key, Func<Task<T>> work, CancellationToken ct) { Locks++; return work(); }
    public void Add(object entity)
    {
        Added.Add(entity);
        if (entity is Tenant tenant) Tenant = tenant;
        if (entity is TenantProfile profile) { Tenant!.Profile = profile; profile.Tenant = Tenant; }
        if (entity is AssociationRegistration registration) Registration = registration;
        if (entity is TenantSubscription term) { term.PlanVersion = Version!; Tenant!.Subscriptions.Add(term); }
    }
    public Task SaveAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
    public Task<AssociationRegistration?> GetOwnedDetailsAsync(Guid id, Guid account, CancellationToken ct) => RegistrationAsync(id, account, ct);
    public Task<IReadOnlyDictionary<Guid, AssociationActivationResponse>> GetActivationStatesAsync(Guid account, IReadOnlyCollection<Guid> ids, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, AssociationActivationResponse>>(new Dictionary<Guid, AssociationActivationResponse>());
    public async Task InTenantLockAsync(Guid id, Func<Tenant?, CancellationToken, Task> work, CancellationToken ct) { Locks++; await work(Tenant?.TenantId == id ? Tenant : null, ct); Saves++; }
    Task<AssociationRegistration?> ISubscriptionInvoiceCancellationStore.RegistrationAsync(Guid id, CancellationToken ct) => RegistrationByTenantAsync(id, ct);
}

public sealed class FakeAdministratorProvisioning : IAdministratorProvisioning
{
    public Exception? Failure { get; set; }
    public Dictionary<Guid, ProvisionedAdministrator> Accounts { get; } = [];
    public List<(Guid Command, Guid Tenant, Guid Actor, string Email, string Name)> Calls { get; } = [];
    public Task<ProvisionedAdministrator> ProvisionAsync(Guid command, Guid tenant, Guid actor, string email, string name, CancellationToken ct)
    {
        Calls.Add((command, tenant, actor, email, name));
        if (Failure is not null) throw Failure;
        if (!Accounts.TryGetValue(command, out var result)) Accounts[command] = result = new(TestData.AccountId, true);
        return Task.FromResult(result);
    }
}

public sealed class FakeSubscriptionInvoiceSource : ISubscriptionInvoiceSource
{
    public SubscriptionInvoice Result { get; set; }
    public List<(Guid Tenant, Guid Subscription)> Calls { get; } = [];
    public FakeSubscriptionInvoiceSource(TenantSubscription term) => Result = new(Guid.NewGuid(), "PLATFORM_SUBSCRIPTION", term.SubscriptionId, term.TenantId, "TENANT", term.TenantId, "PLATFORM", false, "VOID", 0, term.PlanVersion.PriceAmount);
    public Task<SubscriptionInvoice> GetAsync(Guid tenant, Guid subscription, CancellationToken ct) { Calls.Add((tenant, subscription)); return Task.FromResult(Result); }
}
