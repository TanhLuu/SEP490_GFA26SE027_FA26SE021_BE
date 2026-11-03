using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantSupportRequests;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.Storage;

namespace BizConnect.PlatformTenant.UnitTests;
public sealed class FixedClock : TimeProvider
{
    public static readonly DateTimeOffset T0 = new(2026, 10, 31, 3, 0, 0, TimeSpan.Zero);
    public DateTimeOffset Now { get; set; } = T0;

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Configurable principal: Super Admin, association operator of one tenant, or business owner of one company.</summary>
public sealed class TestAccount : ICurrentAccount
{
    public bool IsAuthenticated { get; set; } = true;
    public Guid? AccountId { get; set; } = Guid.NewGuid();
    public Guid? TenantId { get; set; }
    public Guid? CompanyId { get; set; }
    public bool IsSuperAdmin { get; set; }
    public List<string> RoleList { get; } = new();
    public HashSet<string> PermissionSet { get; } = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyCollection<string> Roles => RoleList;
    public IReadOnlyCollection<string> Permissions => PermissionSet;

    public bool HasPermission(string permission) => PermissionSet.Contains(permission);
    public static TestAccount SuperAdmin() => new()
    {
        IsSuperAdmin = true
    };
    public static TestAccount Association(Guid tenantId, params string[] permissions)
    {
        var account = new TestAccount
        {
            TenantId = tenantId
        };
        account.RoleList.Add("ASSOCIATION_ADMIN");
        foreach (var p in permissions)
            account.PermissionSet.Add(p);
        return account;
    }

    public static TestAccount Business(Guid companyId)
    {
        var account = new TestAccount
        {
            CompanyId = companyId
        };
        account.RoleList.Add("BUSINESS_OWNER");
        return account;
    }
}

public static class Seed
{
    public static Tenant ActiveTenant(Guid? id = null, string code = "HHDN_HN", string name = "Hiep hoi doanh nghiep Ha Noi")
    {
        var tenant = Tenant.CreatePending(id ?? Guid.NewGuid(), code, name, Guid.NewGuid(), FixedClock.T0.AddDays(-30));
        tenant.StartProvisioning(FixedClock.T0.AddDays(-30));
        tenant.Activate(FixedClock.T0.AddDays(-30));
        return tenant;
    }

    public static TenantProfile Profile(Guid tenantId) => TenantProfile.CreateInitial(tenantId, "HHDN Hà Nội", "HHDN", "lienhe@hhdn.vn", "0241234567", "Hà Nội", FixedClock.T0.AddDays(-30));
    /// <summary>Smallest valid PNG header (signature + IHDR 1x1) padded to 40 bytes.</summary>
    public static byte[] Png(int length = 40)
    {
        var bytes = new byte[length];
        new byte[]
        {
            137,
            80,
            78,
            71,
            13,
            10,
            26,
            10,
            0,
            0,
            0,
            13,
            (byte)'I',
            (byte)'H',
            (byte)'D',
            (byte)'R',
            0,
            0,
            0,
            1,
            0,
            0,
            0,
            1
        }.CopyTo(bytes, 0);
        return bytes;
    }
}

public sealed class OpenGate : ITenantOperationalGate
{
    public bool Closed { get; set; }

    public Task EnsureAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken) => Closed ? throw new ConflictException("Association is not operational.", "TENANT_NOT_OPERATIONAL") : Task.CompletedTask;
}

public sealed class MemoryFileStorage : IPrivateFileStorage
{
    public readonly Dictionary<string, byte[]> Objects = new();
    public Task<StoredPrivateFile> PutAsync(string kind, Guid owner, Guid file, byte[] bytes, CancellationToken ct)
    {
        var key = $"{kind}/{owner:N}/{file:N}";
        Objects[key] = bytes;
        return Task.FromResult(new StoredPrivateFile(key, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)), bytes.Length));
    }

    public Task<byte[]> ReadAsync(string kind, Guid owner, string key, string checksum, int size, CancellationToken ct) => Task.FromResult(Objects[key]);
    public Task DeleteAsync(string kind, Guid owner, string key, CancellationToken ct)
    {
        Objects.Remove(key);
        return Task.CompletedTask;
    }
}

public sealed class WorkspaceStore(Tenant tenant, TenantProfile profile) : ITenantWorkspaceStore
{
    public TenantBranding? Branding { get; private set; }

    public Task<Tenant?> ReadAsync(Guid id, bool tracking, CancellationToken ct)
    {
        typeof(Tenant).GetProperty(nameof(Tenant.Profile))!.SetValue(tenant, profile);
        typeof(Tenant).GetProperty(nameof(Tenant.Branding))!.SetValue(tenant, Branding);
        return Task.FromResult<Tenant?>(id == tenant.TenantId ? tenant : null);
    }

    public Task<TenantBranding?> PublicBrandingAsync(string subdomain, CancellationToken ct) => Task.FromResult(Branding);
    public Task<T> InLockAsync<T>(Guid id, Func<Task<T>> work, CancellationToken ct) => work();
    public void Add(object entity)
    {
        if (entity is TenantBranding branding)
            Branding = branding;
        else if (entity is not TenantProfileChange)
            throw new NotSupportedException(entity.GetType().Name);
    }

    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
}

public sealed class SiteSettings : ITenantSiteSettings
{
    public IReadOnlySet<string> ReservedSubdomains { get; } = new HashSet<string>
    {
        "www",
        "admin",
        "api"
    };
    public LandingSettingsView LandingDefaults { get; } = new(null, true, true, true, true, false, 0, true);
}

public sealed class SiteStore : ITenantSiteStore
{
    public readonly Dictionary<string, TenantSiteView> Active = new();
    public TenantSubdomainView? Subdomain { get; set; }

    public readonly HashSet<string> Taken = new();
    public Task<TenantSiteView?> FindActiveAsync(string subdomain, CancellationToken ct) => Task.FromResult(Active.GetValueOrDefault(subdomain));
    public Task<TenantSubdomainView?> GetAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(Subdomain);
    public Task<bool> IsTakenAsync(string subdomain, Guid exceptTenantId, CancellationToken ct) => Task.FromResult(Taken.Contains(subdomain));
    public Task<TenantSubdomainView> SetAsync(Guid tenantId, string? subdomain, long expectedVersion, DateTimeOffset now, CancellationToken ct) => Task.FromResult(Subdomain!with { Subdomain = subdomain, Version = expectedVersion + 1 });
    public Task<LandingSettingsView?> GetLandingAsync(Guid tenantId, CancellationToken ct) => Task.FromResult<LandingSettingsView?>(null);
    public Task<LandingSettingsView> SaveLandingAsync(Guid tenantId, UpdateLandingSettingsRequest request, DateTimeOffset now, CancellationToken ct) => Task.FromResult(new LandingSettingsView(request.Tagline, request.ShowMemberCount, request.ShowPackages, request.ShowEvents, request.ShowNews, request.ShowFeaturedMembers, (request.ExpectedVersion ?? 0) + 1, false));
}

/// <summary>Association directory over an in-memory list with the same filter rules as the SQL query (ACTIVE only, name/short name).</summary>
public sealed class DirectoryQueries : IPlatformListStore
{
    public Task<bool> TenantExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(true);
    public readonly List<(Tenant Tenant, TenantProfile Profile)> Rows = new();
    public Task<PagedResponse<AssociationDirectoryItemResponse>> GetAssociationDirectoryAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var term = search?.Trim().ToLowerInvariant();
        var items = Rows.Where(r => r.Tenant.Status == TenantStatus.ACTIVE && (string.IsNullOrEmpty(term) || r.Profile.DisplayName.ToLowerInvariant().Contains(term) || r.Profile.ShortName?.ToLowerInvariant().Contains(term) == true)).OrderBy(r => r.Profile.DisplayName).Select(r => new AssociationDirectoryItemResponse(r.Tenant.TenantId, r.Profile.DisplayName, r.Profile.ShortName)).ToList();
        return Task.FromResult(new PagedResponse<AssociationDirectoryItemResponse>(items.Skip((page - 1) * pageSize).Take(pageSize).ToArray(), page, pageSize, items.Count, (int)Math.Ceiling(items.Count / (double)pageSize)));
    }

    public Task<PagedResponse<AssociationRegistrationListItemResponse>> GetMyRegistrationsAsync(Guid accountId, int page, int pageSize, CancellationToken ct) => throw new NotSupportedException();
    public Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct, SupportRequestFilter? filter = null) => throw new NotSupportedException();
    public Task<PagedResponse<SupportRequestListItemResponse>> GetCompanySupportRequestsAsync(Guid companyId, int page, int pageSize, CancellationToken ct) => Task.FromResult(new PagedResponse<SupportRequestListItemResponse>([], page, pageSize, 0, 0));
    public Task<AssociationColorsResponse?> GetAssociationColorsAsync(Guid tenantId, CancellationToken ct) => throw new NotSupportedException();
}

// In-memory subscription unit of work; navigations model EF relationship fixup.
public sealed class RecordingSubscriptions : ISubscriptionReadStore, ISubscriptionDetailStore, ISubscriptionWriteStore, ISubscriptionSessionStore, ISubscriptionMaintenanceStore
{
    public readonly List<string> Calls = new();
    private Tenant? current;
    private readonly Dictionary<Guid, PlanVersion> versions = new();
    private bool activating;
    private static void Set<T>(T entity, string property, object value) => typeof(T).GetProperty(property)!.SetValue(entity, value);
    private PlanVersion Version(Guid id, Guid? planId = null)
    {
        if (versions.TryGetValue(id, out var existing))
            return existing;
        var plan = PlatformPlan.Create("FIXTURE_" + Guid.NewGuid().ToString("N"), "Fixture plan", null, CatalogStatus.ACTIVE, FixedClock.T0.AddDays(-30));
        if (planId is { } pid)
            Set(plan, nameof(PlatformPlan.PlanId), pid);
        var version = PlanVersion.Create(plan.PlanId, 1, 1_000_000m, BillingPeriod.MONTHLY, FixedClock.T0.AddDays(-30), null, FixedClock.T0.AddDays(-30), [], []);
        Set(version, nameof(PlanVersion.PlanVersionId), id);
        Set(version, nameof(PlanVersion.Plan), plan);
        versions[id] = version;
        return version;
    }

    private Tenant Ensure(Guid id)
    {
        if (current is not null)
            return current;
        current = Seed.ActiveTenant(id);
        var version = Version(Guid.NewGuid());
        var term = TenantSubscription.CreateInitial(id, version.PlanVersionId, BillingPeriod.MONTHLY, FixedClock.T0.AddDays(-2));
        term.ConfirmVerifiedPayment(Guid.NewGuid(), FixedClock.T0.AddDays(-2));
        term.Activate(FixedClock.T0.AddDays(-2), BillingPeriod.MONTHLY);
        Attach(term);
        return current;
    }

    private void Attach(TenantSubscription term)
    {
        Set(term, nameof(TenantSubscription.Tenant), current!);
        Set(term, nameof(TenantSubscription.PlanVersion), Version(term.PlanVersionId));
        ((ICollection<TenantSubscription>)current!.Subscriptions).Add(term);
    }

    public void PrepareActivation(Guid tenant, Guid subscription)
    {
        Ensure(tenant);
        var version = Version(Guid.NewGuid());
        var next = TenantSubscription.CreateNext(tenant, version.PlanVersionId, BillingPeriod.MONTHLY, FixedClock.T0, FixedClock.T0, SubscriptionOperation.CHANGE_PLAN);
        Set(next, nameof(TenantSubscription.SubscriptionId), subscription);
        next.ConfirmVerifiedPayment(Guid.NewGuid(), FixedClock.T0);
        Attach(next);
        activating = true;
    }

    public Task<bool> ExistsAsync(Guid tenant, CancellationToken ct) => Task.FromResult(true);
    public Task<SubscriptionPageData> PageAsync(Guid tenant, int page, int size, CancellationToken ct)
    {
        Calls.Add("page");
        return Task.FromResult(new SubscriptionPageData([], 0));
    }

    public Task<TenantSubscription?> FindAsync(Guid tenant, Guid id, CancellationToken ct)
    {
        Calls.Add("get");
        return Task.FromResult(Ensure(tenant).Subscriptions.SingleOrDefault(s => s.SubscriptionId == id));
    }

    public Task<TenantSubscription[]> ActiveAsync(Guid tenant, CancellationToken ct)
    {
        Calls.Add("current");
        return Task.FromResult(Ensure(tenant).Subscriptions.Where(s => s.Status == TenantSubscriptionStatus.ACTIVE).ToArray());
    }

    public Task<Tenant?> TenantAsync(Guid tenant, CancellationToken ct) => Task.FromResult<Tenant?>(Ensure(tenant));
    public Task<PlanVersion?> RenewalTargetAsync(Guid plan, DateTimeOffset now, CancellationToken ct) => Task.FromResult(versions.Values.FirstOrDefault(v => v.PlanId == plan));
    public Task<PlanVersion> VersionDetailsAsync(Guid id, CancellationToken ct) => Task.FromResult(Version(id));
    public Task<SubscriptionInstructionRow[]> InstructionsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) => Task.FromResult(Array.Empty<SubscriptionInstructionRow>());
    public Task<OutboxMessage?> InvoiceRequestAsync(Guid id, CancellationToken ct) => Task.FromResult<OutboxMessage?>(null);
    public Task<AssociationRegistration> RegistrationAsync(Guid tenant, CancellationToken ct) => throw new NotSupportedException();
    public Task<string> QuotaCodeAsync(Guid id, CancellationToken ct) => Task.FromResult("ACTIVE_MEMBERS");
    public Task<bool> NoticeExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(false);
    public Task<Tenant?> LockTenantAsync(Guid id, CancellationToken ct) => Task.FromResult<Tenant?>(Ensure(id));
    public Task LockPlanAsync(Guid id, CancellationToken ct) => Task.CompletedTask;
    public Task<PlanVersion?> LockVersionAsync(Guid id, CancellationToken ct) => Task.FromResult<PlanVersion?>(Version(id));
    public Task<PlanVersion> TrackedVersionAsync(Guid id, CancellationToken ct) => Task.FromResult(Version(id));
    public void Add(object entity)
    {
        if (entity is TenantSubscription term)
        {
            Attach(term);
            Calls.Add($"next:{term.Operation}:{term.Operation == SubscriptionOperation.CHANGE_PLAN}");
        }
        else if (entity is not OutboxMessage)
            throw new NotSupportedException(entity.GetType().Name);
    }

    public Task SaveAsync(CancellationToken ct)
    {
        if (activating)
        {
            Calls.Add("activateNow");
            activating = false;
        }

        return Task.CompletedTask;
    }

    public Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct, string? conflict = null, System.Data.IsolationLevel? isolation = null) => work();
    public void Clear()
    {
    }

    public Task<Guid[]> DueTenantsAsync(DateTimeOffset now, int batchSize, CancellationToken ct) => Task.FromResult(Array.Empty<Guid>());
    public Task<SubscriptionCandidate[]> OverdueAsync(DateTimeOffset now, DateTimeOffset cutoff, int batchSize, CancellationToken ct) => Task.FromResult(Array.Empty<SubscriptionCandidate>());
    public Task<TenantSubscription[]> RenewalCandidatesAsync(DateTimeOffset now, int batchSize, CancellationToken ct) => Task.FromResult(Array.Empty<TenantSubscription>());
}

public sealed class EmptySubscriptionUsage : ITenantLiveUsageReader
{
    public Task<TenantLiveUsage> ReadAsync(Guid tenant, CancellationToken ct) => Task.FromResult(new TenantLiveUsage(tenant, 0, 0, 0, FixedClock.T0, FixedClock.T0.AddMonths(1), FixedClock.T0));
    public Task<AiTenantUsage> AnalysesAsync(Guid tenant, CancellationToken ct) => Task.FromResult(new AiTenantUsage(tenant, FixedClock.T0, FixedClock.T0.AddMonths(1), 0, 0, 0, 0, 0));
}

public sealed class RecordingOperations : ITenantOperationsReader, ITenantOperationsWriter
{
    public readonly List<string> Calls = new();
    private Tenant? current;
    private bool inLock;
    private readonly List<TenantSetting> preferences = [];
    private readonly FeatureDefinition voting = FeatureDefinition.Create("VOTING", "Voting", null, CatalogStatus.ACTIVE);
    private readonly Guid plan = Guid.NewGuid();
    public void PrepareSuspension(Guid id, bool suspend, long version)
    {
        current = Seed.ActiveTenant(id);
        if (!suspend)
            current.Suspend(Guid.NewGuid(), "Fixture suspension", FixedClock.T0.AddDays(-1));
        // Explicit fixture version; no production entity/model changes.
        typeof(Tenant).GetProperty(nameof(Tenant.Version))!.SetValue(current, version);
    }

    public Task<Tenant?> TenantAsync(Guid id, CancellationToken ct)
    {
        current ??= Seed.ActiveTenant(id);
        if (!inLock)
            Calls.Add("features");
        return Task.FromResult<Tenant?>(current);
    }

    public Task<TenantSubscription[]> SubscriptionsAsync(Guid id, CancellationToken ct)
    {
        var subscription = TenantSubscription.CreateInitial(id, plan, BillingPeriod.MONTHLY, FixedClock.T0.AddDays(-2));
        subscription.ConfirmVerifiedPayment(Guid.NewGuid(), FixedClock.T0.AddDays(-2));
        subscription.Activate(FixedClock.T0.AddDays(-2), BillingPeriod.MONTHLY);
        return Task.FromResult(new[] { subscription });
    }

    public Task<FeatureDefinition[]> FeaturesAsync(CancellationToken ct) => Task.FromResult(new[] { voting });
    public Task<Guid[]> PlanFeaturesAsync(Guid id, CancellationToken ct) => Task.FromResult(new[] { voting.FeatureId });
    public Task<TenantSetting[]> PreferencesAsync(Guid id, CancellationToken ct) => Task.FromResult(preferences.ToArray());
    public Task<PlanVersionQuota[]> PlanQuotasAsync(Guid id, CancellationToken ct) => Task.FromResult(Array.Empty<PlanVersionQuota>());
    public Task<Guid?> OwnerAsync(Guid id, CancellationToken ct) => Task.FromResult<Guid?>(null);
    public Task<AssociationVerification[]> OwnedSuspensionsAsync(Guid id, CancellationToken ct) => Task.FromResult(Array.Empty<AssociationVerification>());
    public async Task<T> InLockAsync<T>(Guid id, Func<Tenant?, Task<T>> work, CancellationToken ct)
    {
        current ??= Seed.ActiveTenant(id);
        inLock = true;
        try
        {
            return await work(current);
        }
        finally
        {
            inLock = false;
        }
    }

    public Task SaveAsync(string? conflict, CancellationToken ct)
    {
        if (preferences.Count > 0)
            Calls.Add($"set:VOTING:{preferences.Last().IsEnabled}");
        else if (current is not null)
            Calls.Add(current.Status == TenantStatus.SUSPENDED ? "suspend" : "restore");
        return Task.CompletedTask;
    }

    public void AddPreference(TenantSetting setting) => preferences.Add(setting);
    public void AddOutbox(OutboxMessage message)
    {
    }
}

/// <summary>One association's change-request unit of work; WriteAsync runs the work on the locked unit directly.</summary>
public sealed class ChangeRequestStore(Tenant tenant, TenantProfile profile) : ITenantChangeRequestStore, ITenantChangeUnit
{
    public List<TenantChangeRequest> Requests { get; } = new();
    public List<object> Added { get; } = new();
    public int Attachments { get; set; }
    public Tenant Tenant { get; } = tenant;
    public TenantProfile Profile { get; } = profile;

    public Task<IReadOnlyList<TenantChangeRequest>> ListAsync(Guid? tenantId, TenantChangeRequestStatus? status, CancellationToken ct) => Task.FromResult<IReadOnlyList<TenantChangeRequest>>(Requests.Where(r => status == null || r.Status == status).ToList());
    public Task<TenantChangeRequest?> FindAsync(Guid requestId, CancellationToken ct) => Task.FromResult(Requests.FirstOrDefault(x => x.RequestId == requestId));
    public Task<IReadOnlyList<TenantChangeAttachmentInfo>> AttachmentsAsync(TenantChangeRequest request, CancellationToken ct) => Task.FromResult<IReadOnlyList<TenantChangeAttachmentInfo>>([]);
    public Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId, CancellationToken ct) => Task.FromResult<TenantChangeAttachment?>(null);
    public Task<IReadOnlyList<TenantProfileChange>> ProfileChangesAsync(Guid tenantId, CancellationToken ct) => Task.FromResult<IReadOnlyList<TenantProfileChange>>(Added.OfType<TenantProfileChange>().ToList());
    public Task<IReadOnlyDictionary<Guid, string>> TenantNamesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    public Task<T> CurrentAsync<T>(Guid id, Func<Tenant?, T> project, CancellationToken ct)
    {
        typeof(Tenant).GetProperty(nameof(Tenant.Profile))!.SetValue(Tenant, Profile);
        return Task.FromResult(project(Tenant));
    }

    public async Task<T> WriteAsync<T>(Guid id, Func<Task> guard, Func<ITenantChangeUnit?, Task<T>> work, CancellationToken ct)
    {
        await guard();
        return await work(this);
    }

    public Task<TenantChangeRequest?> RequestAsync(Guid requestId) => Task.FromResult(Requests.FirstOrDefault(x => x.RequestId == requestId));
    public Task<bool> HasOpenRequestAsync() => Task.FromResult(Requests.Any(x => TenantChangeStatuses.Open.Contains(x.Status)));
    public Task<int> AttachmentCountAsync(Guid requestId) => Task.FromResult(Attachments);
    public Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId) => Task.FromResult<TenantChangeAttachment?>(null);
    public void Add(object entity)
    {
        Added.Add(entity);
        if (entity is TenantChangeRequest r)
            Requests.Add(r);
    }

    public void Remove(object entity) => Added.Remove(entity);
    public TenantChangeRequest Seed(TenantChangeRequestStatus status, string? legal = null, string? display = "HHDN Thủ đô")
    {
        var request = new TenantChangeRequest
        {
            RequestId = Guid.NewGuid(),
            TenantId = Tenant.TenantId,
            Status = status,
            Reason = "Đổi tên theo quyết định đại hội",
            ProposedLegalName = legal,
            ProposedDisplayName = display,
            RequestedByAccountId = Guid.NewGuid(),
            CreatedAt = FixedClock.T0.AddDays(-1),
            UpdatedAt = FixedClock.T0.AddDays(-1),
            Version = 2
        };
        Requests.Add(request);
        return request;
    }
}

public sealed class DocumentCatalog : IAssociationDocumentCatalog
{
    public Task<IReadOnlyList<AssociationDocumentType>> ListAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<AssociationDocumentType>>([new("ESTABLISHMENT", "Quyết định thành lập", null, true), new("CHARTER", "Điều lệ hiệp hội", null, false)]);
}

public sealed class SupportStore : ISupportRequestStore, ISupportMessageStore, ISupportAttachmentStore, ISupportWriteStore, IAssociationSupportInbox, ICompanySupportRelations
{
    public readonly List<SupportRequest> Requests = new();
    public readonly List<(string Role, string Action, string Body)> Applied = new();
    public readonly HashSet<Guid> CompanyTenants = new();
    public readonly Dictionary<Guid, string> TenantNames = new();
    private readonly List<SupportMessage> messages = [];
    private readonly List<SupportAttachment> files = [];
    public Task<Tenant?> TenantAsync(Guid id, CancellationToken ct) => Task.FromResult<Tenant?>(Seed.ActiveTenant(id));
    public Task<string?> RecipientNameAsync(Guid tenant, CancellationToken ct) => Task.FromResult(TenantNames.GetValueOrDefault(tenant));
    public Task<SupportRequestResponse?> GetTenantRequestAsync(Guid tenant, Guid id, CancellationToken ct) => Task.FromResult(Requests.Where(r => r.TenantId == tenant && r.SupportRequestId == id).Select(SupportRules.View).FirstOrDefault());
    public Task<SupportRequestResponse?> GetCompanyRequestAsync(Guid company, Guid id, CancellationToken ct) => Task.FromResult(Requests.Where(r => r.RequesterCompanyId == company && r.SupportRequestId == id).Select(SupportRules.View).FirstOrDefault());
    public Task<SupportRequestResponse?> GetByIdAsync(Guid id, CancellationToken ct) => Task.FromResult(Requests.Where(r => r.SupportRequestId == id && r.RecipientTenantId == null).Select(SupportRules.View).FirstOrDefault());
    public Task<SupportMessagePage> MessagesAsync(Guid id, int page, int pageSize, CancellationToken ct) => Task.FromResult(new SupportMessagePage([], page, pageSize, 0));
    public Task<SupportMessage?> ExistingAsync(Guid id, Guid actor, Guid client, CancellationToken ct) => Task.FromResult(messages.SingleOrDefault(x => x.SupportRequestId == id && x.AuthorAccountId == actor && x.ClientRequestId == client));
    public Task<SupportAttachment[]> PendingAsync(Guid id, Guid actor, Guid[] ids, CancellationToken ct) => Task.FromResult(files.Where(x => x.SupportRequestId == id && x.UploadedByAccountId == actor && x.MessageId == null && ids.Contains(x.AttachmentId)).ToArray());
    public Task<int> PendingCountAsync(Guid id, Guid actor, CancellationToken ct) => Task.FromResult(files.Count(x => x.SupportRequestId == id && x.UploadedByAccountId == actor && x.MessageId == null));
    public Task<SupportAttachment?> FindAsync(Guid id, Guid attachment, Guid actor, CancellationToken ct) => Task.FromResult(files.SingleOrDefault(x => x.SupportRequestId == id && x.AttachmentId == attachment && (x.MessageId != null || x.UploadedByAccountId == actor)));
    public Task<SupportAttachment[]> LockExpiredAsync(DateTimeOffset cutoff, CancellationToken ct) => Task.FromResult(files.Where(x => x.MessageId == null && x.CreatedAt < cutoff).ToArray());
    public Task<T> InTransactionAsync<T>(Func<Task<T>> work, CancellationToken ct) => work();
    public Task<SupportRequest?> LockAsync(Guid? tenant, Guid id, CancellationToken ct) => Task.FromResult(Requests.SingleOrDefault(x => x.SupportRequestId == id && (tenant == null || x.TenantId == tenant)));
    public void Add(object entity)
    {
        switch (entity)
        {
            case SupportRequest request:
                Requests.Add(request);
                break;
            case SupportMessage message:
                messages.Add(message);
                Applied.Add((message.AuthorRole.ToString(), message.Kind.ToString(), message.Body));
                break;
            case SupportAttachment file:
                files.Add(file);
                break;
            case OutboxMessage:
                break;
            default:
                throw new NotSupportedException(entity.GetType().Name);
        }
    }

    public void Remove(SupportAttachment[] attachments)
    {
        foreach (var file in attachments)
            files.Remove(file);
    }

    public Task SaveAsync(CancellationToken ct) => Task.CompletedTask;
    public Task<IReadOnlyList<SupportRecipient>> RecipientsAsync(IReadOnlySet<Guid> ids, CancellationToken ct) => Task.FromResult<IReadOnlyList<SupportRecipient>>(ids.Where(TenantNames.ContainsKey).Select(id => new SupportRecipient(id, TenantNames[id])).ToList());
    public Task<SupportRequestResponse?> GetAsync(Guid tenant, Guid id, CancellationToken ct) => Task.FromResult(Requests.Where(r => r.RecipientTenantId == tenant && r.SupportRequestId == id).Select(SupportRules.View).FirstOrDefault());
    public Task<PagedResponse<SupportRequestListItemResponse>> ListAsync(Guid tenant, int page, int size, CancellationToken ct) => Task.FromResult(new PagedResponse<SupportRequestListItemResponse>(Requests.Where(r => r.RecipientTenantId == tenant).Select(r => new SupportRequestListItemResponse(r.SupportRequestId, r.TenantId, r.Subject, r.Status, r.CreatedAt, r.ResolvedAt, r.RequesterCompanyId, r.RecipientTenantId)).ToArray(), page, size, 0, 0));
    public Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid company, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(CompanyTenants);
}
