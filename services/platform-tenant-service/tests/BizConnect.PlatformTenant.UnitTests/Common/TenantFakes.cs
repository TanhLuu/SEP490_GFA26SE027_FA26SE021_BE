using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantAvailability;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.Insights;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakeTenantStore : ITenantOperationsReader, ITenantOperationsWriter, ITenantPolicyStore, ITenantAvailabilityStore, ITenantWorkspaceStore, ITenantSiteStore, ITenantSiteWriteStore, ITenantSiteSettings, IInsightsStore
{
    public Tenant? Row { get; set; } = TestData.Tenant();
    public TenantLandingSettings? Landing { get; set; }
    public List<FeatureDefinition> Features { get; } = [];
    public List<TenantSetting> Preferences { get; } = [];
    public List<object> Added { get; } = [];
    public List<AssociationVerification> Suspensions { get; } = [];
    public HashSet<string> Taken { get; } = [];
    public bool LegalApproved { get; set; } = true;
    public Guid? Owner { get; set; } = TestData.AccountId;
    public int Saves { get; private set; }
    public int Reads { get; private set; }
    public int Locks { get; private set; }
    public Exception? Failure { get; set; }
    public IReadOnlySet<string> ReservedSubdomains { get; } = new HashSet<string> { "admin", "www" };
    public LandingSettingsView LandingDefaults { get; } = new(null, true, true, true, true, true, 0, true);

    public FakeTenantStore() => TestData.Term(Row!);
    public Task<Tenant?> TenantAsync(Guid id, CancellationToken ct) { Reads++; return Task.FromResult(Row?.TenantId == id ? Row : null); }
    public Task<Tenant?> ReadAsync(Guid id, bool tracking, CancellationToken ct) => TenantAsync(id, ct);
    public Task<TenantSubscription[]> SubscriptionsAsync(Guid id, CancellationToken ct) => Task.FromResult(Row?.TenantId == id ? Row.Subscriptions.ToArray() : []);
    public Task<TenantSubscription[]> TermsAsync(Guid id, bool activeOnly, CancellationToken ct) => Task.FromResult(Row?.TenantId == id ? Row.Subscriptions.Where(t => !activeOnly || t.Status == TenantSubscriptionStatus.ACTIVE).ToArray() : []);
    public Task<FeatureDefinition[]> FeaturesAsync(CancellationToken ct) => Task.FromResult(Features.ToArray());
    public Task<Guid[]> PlanFeaturesAsync(Guid version, CancellationToken ct) => Task.FromResult(Row!.Subscriptions.SelectMany(s => s.PlanVersion.Features).Where(f => f.PlanVersionId == version).Select(f => f.FeatureId).ToArray());
    public Task<TenantSetting[]> PreferencesAsync(Guid id, CancellationToken ct) => Task.FromResult(Preferences.Where(p => p.TenantId == id).ToArray());
    public Task<PlanVersionQuota[]> PlanQuotasAsync(Guid version, CancellationToken ct) => Task.FromResult(Row!.Subscriptions.SelectMany(s => s.PlanVersion.Quotas).Where(q => q.PlanVersionId == version).ToArray());
    public Task<Guid?> OwnerAsync(Guid id, CancellationToken ct) => Task.FromResult(Owner);
    public Task<AssociationVerification[]> OwnedSuspensionsAsync(Guid id, CancellationToken ct) => Task.FromResult(Suspensions.Where(s => s.TenantId == id && s.SuspendedByCase).ToArray());
    public Task<AssociationVerification[]> OpenRequestsAsync(Guid id, CancellationToken ct) => Task.FromResult(Suspensions.Where(s => s.TenantId == id && s.Kind == AssociationVerificationKind.REVERIFICATION
        && s.Status is AssociationVerificationStatus.DRAFT or AssociationVerificationStatus.NEED_MORE_INFO).ToArray());
    public Task<AssociationVerification?> OpenDossierAsync(Guid id, CancellationToken ct) => Task.FromResult<AssociationVerification?>(null);
    public Task<DateTimeOffset?> SuspendedAtAsync(Guid id, CancellationToken ct) => Task.FromResult(Row?.Status == TenantStatus.SUSPENDED ? Row.StatusHistory.Last(h => h.ToStatus == TenantStatus.SUSPENDED).ChangedAt : (DateTimeOffset?)null);
    public Task<TenantOperation?> OperationAsync(Guid id, CancellationToken ct) => Task.FromResult<TenantOperation?>(null);
    public void AddDossierHistory(AssociationVerificationHistory history) => Added.Add(history);
    public Task<T> InSnapshotAsync<T>(Func<Task<T>> work, CancellationToken ct) => work();
    public async Task<T> InLockAsync<T>(Guid id, Func<Tenant?, Task<T>> work, CancellationToken ct)
    {
        Locks++;
        if (Failure is not null) throw Failure;
        return await work(Row?.TenantId == id ? Row : null);
    }
    public async Task<T> InLockAsync<T>(Guid id, Func<Task<T>> work, CancellationToken ct)
    {
        Locks++;
        if (Failure is not null) throw Failure;
        return await work();
    }
    public Task SaveAsync(string? conflict, CancellationToken ct) { Saves++; return Task.CompletedTask; }
    public Task SaveAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
    public void AddPreference(TenantSetting preference) { Preferences.Add(preference); Added.Add(preference); }
    public void AddOutbox(OutboxMessage message) => Added.Add(message);
    public void Add(object entity)
    {
        Added.Add(entity);
        if (entity is TenantBranding branding) { Row!.Branding = branding; branding.Tenant = Row; }
    }
    public Task<TenantStatusHistory?> LastChangeAsync(Guid id, TenantStatus status, CancellationToken ct) =>
        Task.FromResult(Row?.StatusHistory.Where(h => h.TenantId == id && h.ToStatus == status).OrderByDescending(h => h.ChangedAt).FirstOrDefault());
    public Task<bool> LegalApprovedAsync(Guid id, CancellationToken ct) => Task.FromResult(LegalApproved);
    public Task<TenantBranding?> PublicBrandingAsync(string label, CancellationToken ct) => Task.FromResult(Row?.Status == TenantStatus.ACTIVE && Row.Subdomain == label ? Row.Branding : null);
    public Task<TenantSiteView?> FindActiveAsync(string label, CancellationToken ct)
    {
        Reads++;
        return Task.FromResult(Row?.Status == TenantStatus.ACTIVE && Row.Subdomain == label
            ? new TenantSiteView(Row.TenantId, label, Row.Profile!.DisplayName, Row.Profile.ShortName, Row.Branding?.PrimaryColor, Row.Branding?.SecondaryColor, Landing: ViewLanding()) : null);
    }
    public Task<TenantSubdomainView?> GetAsync(Guid id, CancellationToken ct) => Task.FromResult(Row?.TenantId == id
        ? new TenantSubdomainView(id, Row.TenantCode, Row.Subdomain, Row.Version, Row.Profile?.ShortName, CanManageSubdomain: Row.CanManageSubdomain()) : null);
    public Task<bool> IsTakenAsync(string label, Guid except, CancellationToken ct) => Task.FromResult(Taken.Contains(label));
    public Task<LandingSettingsView?> GetLandingAsync(Guid id, CancellationToken ct) => Task.FromResult(Row?.TenantId == id ? ViewLanding() : null);
    private LandingSettingsView? ViewLanding() => Landing is null ? null : new(Landing.Tagline, Landing.ShowMemberCount, Landing.ShowPackages, Landing.ShowEvents, Landing.ShowNews, Landing.ShowFeaturedMembers, Landing.Version, false);
    public Task<TenantLandingSettings?> LandingAsync(Guid id, CancellationToken ct) => Task.FromResult(Landing?.TenantId == id ? Landing : null);
    public void Add(TenantLandingSettings landing) { Landing = landing; Added.Add(landing); }
    public Task SaveSubdomainAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
    public Task SaveLandingAsync(CancellationToken ct) { Saves++; return Task.CompletedTask; }
    public Task<TenantStatusHistory[]> HistoryAsync(Guid? tenant, Guid? after, int size, CancellationToken ct)
    {
        Reads++;
        return Task.FromResult((Row?.StatusHistory ?? []).Where(h => (tenant is null || h.TenantId == tenant) && (after is null || h.HistoryId.CompareTo(after.Value) > 0)).OrderBy(h => h.HistoryId).Take(size + 1).ToArray());
    }
}

/// <summary>The other services answer that nothing is open and that the administrator can sign in.</summary>
public sealed class FakeLifecycleFacts : ITenantLifecycleFacts, IUnappliedPayments
{
    public Task<AssociationAdministratorState> AdministratorAsync(Guid tenant, Guid account, CancellationToken ct) => Task.FromResult(new AssociationAdministratorState(tenant, account, true, true, true));
    public Task<TenantCommunityFacts?> CommunityAsync(Guid tenant, CancellationToken ct) => Task.FromResult<TenantCommunityFacts?>(new(0, 0, 0, 0, 0, 0));
    public Task<TenantBillingFacts?> BillingAsync(Guid tenant, CancellationToken ct) => Task.FromResult<TenantBillingFacts?>(new(0, 0));
    public Task<int?> ActiveMembersAsync(Guid tenant, CancellationToken ct) => Task.FromResult<int?>(0);
    public Task<IReadOnlyList<UnappliedPayment>> ListAsync(Guid tenant, CancellationToken ct) => Task.FromResult<IReadOnlyList<UnappliedPayment>>([]);
    public Task ApplyAsync(Guid tenant, Guid payment, CancellationToken ct) => Task.CompletedTask;
    public Task SettleAsync(Guid tenant, Guid payment, Guid actor, string note, DateTimeOffset now, CancellationToken ct) => Task.CompletedTask;
}
