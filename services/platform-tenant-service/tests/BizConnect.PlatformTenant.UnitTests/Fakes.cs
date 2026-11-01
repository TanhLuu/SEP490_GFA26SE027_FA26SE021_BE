using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Application.TenantSites;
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

    public static TestAccount SuperAdmin() => new() { IsSuperAdmin = true };
    public static TestAccount Association(Guid tenantId, params string[] permissions)
    {
        var account = new TestAccount { TenantId = tenantId };
        account.RoleList.Add("ASSOCIATION_ADMIN");
        foreach (var p in permissions) account.PermissionSet.Add(p);
        return account;
    }
    public static TestAccount Business(Guid companyId)
    {
        var account = new TestAccount { CompanyId = companyId };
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
    public static TenantProfile Profile(Guid tenantId) =>
        TenantProfile.CreateInitial(tenantId, "HHDN Hà Nội", "HHDN", "lienhe@hhdn.vn", "0241234567", "Hà Nội", FixedClock.T0.AddDays(-30));

    /// <summary>Smallest valid PNG header (signature + IHDR 1x1) padded to 40 bytes.</summary>
    public static byte[] Png(int length = 40)
    {
        var bytes = new byte[length];
        new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 0, 1, 0, 0, 0, 1 }.CopyTo(bytes, 0);
        return bytes;
    }
}

public sealed class OpenGate : ITenantOperationalGate
{
    public bool Closed { get; set; }
    public Task EnsureAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken)
        => Closed ? throw new ConflictException("Association is not operational.", "TENANT_NOT_OPERATIONAL") : Task.CompletedTask;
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
    public Task DeleteAsync(string kind, Guid owner, string key, CancellationToken ct) { Objects.Remove(key); return Task.CompletedTask; }
}

public sealed class WorkspaceRepository(Tenant tenant, TenantProfile profile) : ITenantWorkspaceRepository
{
    public TenantBranding? Branding { get; private set; }
    public Task<TenantProfile?> GetProfileAsync(Guid tenantId, CancellationToken cancellationToken)
        => Task.FromResult<TenantProfile?>(tenantId == tenant.TenantId ? profile : null);
    public Task<TenantProfile> UpdateProfileAsync(Guid tenantId, string? description, Guid actorId, DateTimeOffset updatedAt,
        DateTimeOffset? expectedUpdatedAt, CancellationToken cancellationToken)
    {
        if (expectedUpdatedAt is not null && expectedUpdatedAt != profile.UpdatedAt) throw new ConflictException("Stale profile.", "CONCURRENCY_CONFLICT");
        profile.UpdateDescription(description, updatedAt);
        return Task.FromResult(profile);
    }
    public Task<TenantBranding?> GetBrandingAsync(Guid tenantId, CancellationToken cancellationToken) => Task.FromResult(Branding);
    public Task<TenantBranding?> GetPublicBrandingAsync(string subdomain, CancellationToken cancellationToken) => Task.FromResult(Branding);
    public Task<(TenantBranding Branding, string? PreviousKey)> SetBrandingImageAsync(Guid tenantId, bool favicon, string? key, string? contentType,
        string? checksum, int? size, Guid actorId, DateTimeOffset now, DateTimeOffset? expectedUpdatedAt, CancellationToken cancellationToken)
    {
        Branding ??= TenantBranding.Create(tenantId, null, null, null, null, now.AddDays(-1));
        var previous = favicon ? Branding.FaviconObjectKey : Branding.LogoObjectKey;
        Branding.SetImage(favicon, key, contentType, checksum, size, now);
        return Task.FromResult((Branding, previous));
    }
    public Task<TenantBranding> UpsertBrandingAsync(Guid tenantId, string? logoObjectKey, string? faviconObjectKey, string? primaryColor,
        string? secondaryColor, Guid actorId, DateTimeOffset updatedAt, DateTimeOffset? expectedUpdatedAt, CancellationToken cancellationToken)
    {
        if (Branding is null) Branding = TenantBranding.Create(tenantId, null, null, primaryColor, secondaryColor, updatedAt);
        else Branding.Update(Branding.LogoObjectKey, Branding.FaviconObjectKey, primaryColor, secondaryColor, updatedAt);
        return Task.FromResult(Branding);
    }
}

public sealed class SiteSettings : ITenantSiteSettings
{
    public IReadOnlySet<string> ReservedSubdomains { get; } = new HashSet<string> { "www", "admin", "api" };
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
    public Task<TenantSubdomainView> SetAsync(Guid tenantId, string? subdomain, long expectedVersion, DateTimeOffset now, CancellationToken ct)
        => Task.FromResult(Subdomain! with { Subdomain = subdomain, Version = expectedVersion + 1 });
    public Task<LandingSettingsView?> GetLandingAsync(Guid tenantId, CancellationToken ct) => Task.FromResult<LandingSettingsView?>(null);
    public Task<LandingSettingsView> SaveLandingAsync(Guid tenantId, UpdateLandingSettingsRequest request, DateTimeOffset now, CancellationToken ct)
        => Task.FromResult(new LandingSettingsView(request.Tagline, request.ShowMemberCount, request.ShowPackages, request.ShowEvents,
            request.ShowNews, request.ShowFeaturedMembers, (request.ExpectedVersion ?? 0) + 1, false));
}

/// <summary>Association directory over an in-memory list with the same filter rules as the SQL query (ACTIVE only, name/short name).</summary>
public sealed class DirectoryQueries : IPlatformListQueries
{
    public readonly List<(Tenant Tenant, TenantProfile Profile)> Rows = new();
    public Task<PagedResponse<AssociationDirectoryItemResponse>> GetAssociationDirectoryAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var term = search?.Trim().ToLowerInvariant();
        var items = Rows.Where(r => r.Tenant.Status == TenantStatus.ACTIVE && (string.IsNullOrEmpty(term)
                || r.Profile.DisplayName.ToLowerInvariant().Contains(term) || r.Profile.ShortName?.ToLowerInvariant().Contains(term) == true))
            .OrderBy(r => r.Profile.DisplayName).Select(r => new AssociationDirectoryItemResponse(r.Tenant.TenantId, r.Profile.DisplayName, r.Profile.ShortName)).ToList();
        return Task.FromResult(new PagedResponse<AssociationDirectoryItemResponse>(items.Skip((page - 1) * pageSize).Take(pageSize).ToArray(),
            page, pageSize, items.Count, (int)Math.Ceiling(items.Count / (double)pageSize)));
    }
    public Task<PagedResponse<AssociationRegistrationListItemResponse>> GetMyRegistrationsAsync(Guid accountId, int page, int pageSize, CancellationToken ct) => throw new NotSupportedException();
    public Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct, SupportRequestFilter? filter = null) => throw new NotSupportedException();
    public Task<PagedResponse<SupportRequestListItemResponse>> GetCompanySupportRequestsAsync(Guid companyId, int page, int pageSize, CancellationToken ct)
        => Task.FromResult(new PagedResponse<SupportRequestListItemResponse>([], page, pageSize, 0, 0));
    public Task<AssociationColorsResponse> GetAssociationColorsAsync(Guid tenantId, CancellationToken ct) => throw new NotSupportedException();
}

/// <summary>Records each delegated repository call; returns default because these cases assert the guard, not the projection.</summary>
public sealed class RecordingSubscriptions : ISubscriptionRepository
{
    public readonly List<string> Calls = new();
    public Task<PagedResponse<SubscriptionResponse>> GetPageAsync(Guid tenantId, int page, int pageSize, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("page"); return Task.FromResult<PagedResponse<SubscriptionResponse>>(null!); }
    public Task<SubscriptionResponse> GetAsync(Guid tenantId, Guid subscriptionId, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("get"); return Task.FromResult<SubscriptionResponse>(null!); }
    public Task<SubscriptionResponse> GetCurrentAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("current"); return Task.FromResult<SubscriptionResponse>(null!); }
    public Task<SubscriptionRenewalPreviewResponse> GetRenewalPreviewAsync(Guid tenantId, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("preview"); return Task.FromResult<SubscriptionRenewalPreviewResponse>(null!); }
    public Task<SubscriptionChangeResponse> RenewAsync(Guid tenantId, RenewSubscriptionRequest request, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("renew"); return Task.FromResult<SubscriptionChangeResponse>(null!); }
    public Task<SubscriptionChangeResponse> CreateNextAsync(Guid tenantId, Guid targetPlanVersionId, SubscriptionOperation operation, DateTimeOffset now, CancellationToken cancellationToken, bool activateImmediately = false)
    { Calls.Add($"next:{operation}:{activateImmediately}"); return Task.FromResult<SubscriptionChangeResponse>(null!); }
    public Task<SubscriptionResponse> ActivateNowAsync(Guid tenantId, Guid subscriptionId, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("activateNow"); return Task.FromResult<SubscriptionResponse>(null!); }
    public Task<SubscriptionResponse> CancelAsync(Guid tenantId, Guid subscriptionId, string reason, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("cancel:" + reason); return Task.FromResult<SubscriptionResponse>(null!); }
    public Task<int> TransitionDueAsync(DateTimeOffset now, int batchSize, CancellationToken cancellationToken) { Calls.Add("transition"); return Task.FromResult(0); }
}

public sealed class RecordingOperations : ITenantOperationsRepository
{
    public readonly List<string> Calls = new();
    public Task<TenantLifecycleResponse> ChangeSuspensionAsync(Guid tenantId, Guid actorId, bool suspend, TenantSuspensionRequest request, DateTimeOffset now, CancellationToken ct)
    { Calls.Add(suspend ? "suspend" : "restore"); return Task.FromResult<TenantLifecycleResponse>(null!); }
    public Task<EffectiveEntitlementsResponse> GetEffectiveFeaturesAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken) { Calls.Add("features"); return Task.FromResult<EffectiveEntitlementsResponse>(null!); }
    public Task<EffectiveFeatureResponse> SetFeaturePreferenceAsync(Guid tenantId, string featureCode, bool enabled, DateTimeOffset at, CancellationToken cancellationToken)
    { Calls.Add($"set:{featureCode}:{enabled}"); return Task.FromResult<EffectiveFeatureResponse>(null!); }
    public Task<EffectiveQuotasResponse> GetEffectiveQuotasAsync(Guid tenantId, DateTimeOffset at, CancellationToken cancellationToken) { Calls.Add("quotas"); return Task.FromResult<EffectiveQuotasResponse>(null!); }
    public Task<IReadOnlyList<TenantUsageResponse>> GetUsageAsync(Guid tenantId, Guid? quotaId, DateTimeOffset? periodStart, DateTimeOffset? periodEnd, DateTimeOffset now, CancellationToken cancellationToken)
    { Calls.Add("usage"); return Task.FromResult<IReadOnlyList<TenantUsageResponse>>([]); }
    public Task<TenantLifecycleResponse> ReactivateAsync(Guid tenantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("reactivate"); return Task.FromResult<TenantLifecycleResponse>(null!); }
    public Task<TenantLifecycleResponse> StartClosingAsync(Guid tenantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("startClosing"); return Task.FromResult<TenantLifecycleResponse>(null!); }
    public Task<TenantLifecycleResponse> CloseAsync(Guid tenantId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) { Calls.Add("close"); return Task.FromResult<TenantLifecycleResponse>(null!); }
}

/// <summary>One association's change-request unit of work; WriteAsync runs the work on the locked unit directly.</summary>
public sealed class ChangeRequestStore(Tenant tenant, TenantProfile profile) : ITenantChangeRequestRepository, ITenantChangeUnit
{
    public List<TenantChangeRequest> Requests { get; } = new();
    public List<object> Added { get; } = new();
    public int Attachments { get; set; }
    public Tenant Tenant { get; } = tenant;
    public TenantProfile Profile { get; } = profile;
    public Task<IReadOnlyList<TenantChangeRequest>> ListAsync(Guid? tenantId, TenantChangeRequestStatus? status, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<TenantChangeRequest>>(Requests.Where(r => status == null || r.Status == status).ToList());
    public Task<TenantChangeRequest?> FindAsync(Guid requestId, CancellationToken ct) => Task.FromResult(Requests.FirstOrDefault(x => x.RequestId == requestId));
    public Task<IReadOnlyList<TenantChangeAttachmentInfo>> AttachmentsAsync(TenantChangeRequest request, CancellationToken ct) => Task.FromResult<IReadOnlyList<TenantChangeAttachmentInfo>>([]);
    public Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId, CancellationToken ct) => Task.FromResult<TenantChangeAttachment?>(null);
    public Task<IReadOnlyList<TenantProfileChange>> ProfileChangesAsync(Guid tenantId, CancellationToken ct) => Task.FromResult<IReadOnlyList<TenantProfileChange>>(Added.OfType<TenantProfileChange>().ToList());
    public Task<IReadOnlyDictionary<Guid, string>> TenantNamesAsync(IReadOnlyCollection<Guid> tenantIds, CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string>());
    public Task<TenantCurrentValues> CurrentAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(new TenantCurrentValues(Tenant.LegalName,
        Profile.DisplayName, Profile.ShortName, Profile.ContactEmail, Profile.ContactPhone, Profile.AddressText, Tenant.Status.ToString()));
    public Task<T> WriteAsync<T>(Guid tenantId, bool requireOperational, Func<ITenantChangeUnit, Task<T>> work, CancellationToken ct) => work(this);
    public Task<TenantChangeRequest?> RequestAsync(Guid requestId) => Task.FromResult(Requests.FirstOrDefault(x => x.RequestId == requestId));
    public Task<bool> HasOpenRequestAsync() => Task.FromResult(Requests.Any(x => TenantChangeStatuses.Open.Contains(x.Status)));
    public Task<int> AttachmentCountAsync(Guid requestId) => Task.FromResult(Attachments);
    public Task<TenantChangeAttachment?> AttachmentAsync(Guid requestId, Guid attachmentId) => Task.FromResult<TenantChangeAttachment?>(null);
    public void Add(object entity) { Added.Add(entity); if (entity is TenantChangeRequest r) Requests.Add(r); }
    public void Remove(object entity) => Added.Remove(entity);

    public TenantChangeRequest Seed(TenantChangeRequestStatus status, string? legal = null, string? display = "HHDN Thủ đô")
    {
        var request = new TenantChangeRequest
        {
            RequestId = Guid.NewGuid(), TenantId = Tenant.TenantId, Status = status, Reason = "Đổi tên theo quyết định đại hội",
            ProposedLegalName = legal, ProposedDisplayName = display, RequestedByAccountId = Guid.NewGuid(),
            CreatedAt = FixedClock.T0.AddDays(-1), UpdatedAt = FixedClock.T0.AddDays(-1), Version = 2
        };
        Requests.Add(request);
        return request;
    }
}

public sealed class DocumentCatalog : IAssociationDocumentCatalog
{
    public Task<IReadOnlyList<AssociationDocumentType>> ListAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<AssociationDocumentType>>([
            new("ESTABLISHMENT", "Quyết định thành lập", null, true),
            new("CHARTER", "Điều lệ hiệp hội", null, false)]);
}

public sealed class SupportStore : ISupportRepository, ISupportConversationRepository, IAssociationSupportInbox, ICompanySupportRelations
{
    public readonly List<SupportRequest> Requests = new();
    public readonly List<(string Role, string Action, string Body)> Applied = new();
    public readonly HashSet<Guid> CompanyTenants = new();
    public readonly Dictionary<Guid, string> TenantNames = new();

    private static SupportRequestResponse View(SupportRequest r) => new(r.SupportRequestId, r.TenantId, r.RequesterAccountId, r.Subject,
        r.Description, r.Status, r.CreatedAt, r.ResolvedAt, r.Version, r.ResolutionText, r.RequesterCompanyId, r.RecipientTenantId);
    public Task<SupportRequestResponse> CreateAsync(Guid tenantId, Guid requesterId, CreateSupportRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var entity = SupportRequest.Create(tenantId, requesterId, request.Subject, request.Description, now);
        Requests.Add(entity);
        return Task.FromResult(View(entity));
    }
    public Task<SupportRequestResponse?> GetTenantRequestAsync(Guid tenantId, Guid requestId, CancellationToken cancellationToken)
        => Task.FromResult(Requests.Where(r => r.TenantId == tenantId && r.SupportRequestId == requestId).Select(View).FirstOrDefault());
    public Task<SupportRequestResponse> CreateForCompanyAsync(Guid companyId, Guid requesterId, CreateSupportRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var entity = SupportRequest.CreateForCompany(companyId, requesterId, request.Subject, request.Description, now, request.RecipientTenantId);
        Requests.Add(entity);
        return Task.FromResult(View(entity));
    }
    public Task<SupportRequestResponse?> GetCompanyRequestAsync(Guid companyId, Guid requestId, CancellationToken cancellationToken)
        => Task.FromResult(Requests.Where(r => r.RequesterCompanyId == companyId && r.SupportRequestId == requestId).Select(View).FirstOrDefault());
    public Task<SupportRequestResponse?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken)
        => Task.FromResult(Requests.Where(r => r.SupportRequestId == requestId).Select(View).FirstOrDefault());
    public Task<SupportMessagePage> MessagesAsync(Guid requestId, int page, int pageSize, CancellationToken ct)
        => Task.FromResult(new SupportMessagePage([], page, pageSize, 0));
    /// <summary>Applies the same domain transitions as the SQL repository: reply/resolve/reopen on the tracked request.</summary>
    public Task<SupportRequestResponse> ApplyAsync(Guid? tenantId, Guid requestId, Guid actorId, string role, string action, SupportReplyInput input, DateTimeOffset now, CancellationToken ct)
    {
        var r = Requests.Single(x => x.SupportRequestId == requestId);
        var receiver = role is "SA" || (role == "AA" && r.RecipientTenantId is not null);
        switch (action)
        {
            case "REPLY": r.Reply(receiver); break;
            case "RESOLVE": r.Resolve(now, input.Body); break;
            case "REOPEN": r.Reopen(); break;
        }
        Applied.Add((role, action, input.Body));
        return Task.FromResult(View(r));
    }
    public Task<SupportAttachmentView> UploadAsync(Guid? tenantId, Guid requestId, Guid actorId, bool requester, string fileName, string contentType, byte[] content, DateTimeOffset now, CancellationToken ct)
        => Task.FromResult(new SupportAttachmentView(Guid.NewGuid(), fileName, contentType));
    public Task<SupportAttachmentFile> DownloadAsync(Guid requestId, Guid attachmentId, Guid actorId, CancellationToken ct) => throw new NotSupportedException();
    public Task<int> CleanupAttachmentsAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult(0);
    public Task<IReadOnlyList<SupportRecipient>> RecipientsAsync(IReadOnlySet<Guid> ids, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<SupportRecipient>>(ids.Where(TenantNames.ContainsKey).Select(id => new SupportRecipient(id, TenantNames[id])).ToList());
    public Task<SupportRequestResponse?> GetAsync(Guid tenantId, Guid requestId, CancellationToken ct)
        => Task.FromResult(Requests.Where(r => r.RecipientTenantId == tenantId && r.SupportRequestId == requestId).Select(View).FirstOrDefault());
    public Task<PagedResponse<SupportRequestListItemResponse>> ListAsync(Guid tenantId, int page, int size, CancellationToken ct)
        => Task.FromResult(new PagedResponse<SupportRequestListItemResponse>(Requests.Where(r => r.RecipientTenantId == tenantId)
            .Select(r => new SupportRequestListItemResponse(r.SupportRequestId, r.TenantId, r.Subject, r.Status, r.CreatedAt, r.ResolvedAt, r.RequesterCompanyId, r.RecipientTenantId))
            .ToArray(), page, size, 0, 0));
    public Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid companyId, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(CompanyTenants);
}
