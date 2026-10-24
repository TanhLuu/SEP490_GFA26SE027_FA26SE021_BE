using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.TenantSites;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

// Pure rules and handler behaviour; no database fixture.
public sealed class TenantSiteRulesTests
{
    private static readonly IReadOnlySet<string> Reserved = new HashSet<string> { "www", "admin" };

    [Theory]
    [InlineData(" HoaBinh ", "hoabinh")]
    [InlineData("hcm-tech", "hcm-tech")]
    [InlineData("a1b", "a1b")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Labels_AreNormalizedOrCleared(string? input, string? expected) =>
        Assert.Equal(expected, TenantSiteRules.Normalize(input, Reserved));

    [Theory]
    [InlineData("ab")]
    [InlineData("-abc")]
    [InlineData("abc-")]
    [InlineData("a.bc")]
    [InlineData("hòa-bình")]
    [InlineData("www")]
    [InlineData("Admin")]
    public void InvalidOrReservedLabels_AreRejected(string input) =>
        Assert.Throws<ApplicationValidationException>(() => TenantSiteRules.Normalize(input, Reserved));

    [Fact]
    public async Task PublicLookup_GivesTheSameNotFoundForMalformedReservedAndUnknownLabels()
    {
        var store = new Store();
        var handlers = new TenantSiteHandlers(store, new Settings(), TimeProvider.System);
        Assert.Equal("Hiệp hội Hòa Bình", (await handlers.Handle(new GetTenantSiteQuery("HOABINH"), default)).DisplayName);
        // No association choice saved: the configured platform defaults are what the portal shows.
        Assert.Equal(new LandingSettingsView(null, false, true, true, false, true, 0, true), (await handlers.Handle(new GetTenantSiteQuery("hoabinh"), default)).Landing);
        foreach (var label in new[] { "www", "-x-", "unknown" })
            await Assert.ThrowsAsync<NotFoundException>(() => handlers.Handle(new GetTenantSiteQuery(label), default));
        Assert.Equal(new[] { "hoabinh", "hoabinh", "unknown" }, store.Lookups);
        await handlers.Handle(new SetTenantSubdomainCommand(Guid.NewGuid(), new(" New-Site ", 3)), default);
        Assert.Equal(("new-site", 3L), store.Saved);
    }

    [Theory]
    [InlineData("HHDN Hòa Bình", "hhdn-hoa-binh")]
    [InlineData("  VCCI_HCM!! ", "vcci-hcm")]
    [InlineData("Đồng Nai", "dong-nai")]
    [InlineData("A.", null)]
    [InlineData(null, null)]
    public void ShortNames_BecomeCandidateLabels(string? text, string? expected) => Assert.Equal(expected, TenantSiteRules.Slug(text));

    [Fact]
    public async Task Suggestion_PrefersTheShortName_SkipsTakenOrReserved_AndFallsBackToTheCode()
    {
        var store = new Store { ShortName = "HHDN Hòa Bình" };
        var handlers = new TenantSiteHandlers(store, new Settings(), TimeProvider.System);
        Assert.Equal("hhdn-hoa-binh", (await handlers.Handle(new GetTenantSubdomainQuery(Guid.NewGuid()), default)).SuggestedSubdomain);
        store.Taken.Add("hhdn-hoa-binh");
        Assert.Equal("hb-01", (await handlers.Handle(new GetTenantSubdomainQuery(Guid.NewGuid()), default)).SuggestedSubdomain);
        store.ShortName = "WWW"; store.Taken.Add("hb-01");
        Assert.Null((await handlers.Handle(new GetTenantSubdomainQuery(Guid.NewGuid()), default)).SuggestedSubdomain);
    }

    [Fact]
    public void SubdomainAssignmentRequiresCompletedProvisioningAndActivation()
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Tenant.CreatePending(Guid.NewGuid(), "SITE-TEST", "Test association", Guid.NewGuid(), now);
        foreach (var provisioning in new[] { false, true })
        {
            if (provisioning) tenant.StartProvisioning(now);
            var version = tenant.Version;
            Assert.False(tenant.CanManageSubdomain());
            Assert.Throws<DomainValidationException>(() => tenant.ChangeSubdomain("test-site", now));
            Assert.Null(tenant.Subdomain); Assert.Equal(version, tenant.Version);
        }
        tenant.Activate(now);
        Assert.True(tenant.CanManageSubdomain());
        Assert.True(tenant.ChangeSubdomain("test-site", now));
        Assert.Equal("test-site", tenant.Subdomain);
        tenant.Suspend(Guid.NewGuid(), "Test suspension", now);
        Assert.False(tenant.CanManageSubdomain());
        Assert.Throws<DomainValidationException>(() => tenant.ChangeSubdomain("other-site", now));
        Assert.Equal("test-site", tenant.Subdomain);
    }

    [Fact]
    public async Task UnfinishedAssociationsDoNotReceiveSubdomainSuggestions()
    {
        var store = new Store { CanManageSubdomain = false, ShortName = "HHDN Hòa Bình" };
        var handlers = new TenantSiteHandlers(store, new Settings(), TimeProvider.System);
        var view = await handlers.Handle(new GetTenantSubdomainQuery(Guid.NewGuid()), default);
        Assert.False(view.CanManageSubdomain);
        Assert.Null(view.SuggestedSubdomain);
    }

    private sealed class Settings : ITenantSiteSettings
    {
        public IReadOnlySet<string> ReservedSubdomains => Reserved;
        public LandingSettingsView LandingDefaults { get; } = new(null, false, true, true, false, true, 0, true);
    }

    private sealed class Store : ITenantSiteStore
    {
        public List<string> Lookups { get; } = [];
        public (string?, long) Saved;
        public Task<TenantSiteView?> FindActiveAsync(string subdomain, CancellationToken ct)
        {
            Lookups.Add(subdomain);
            return Task.FromResult(subdomain == "hoabinh" ? new TenantSiteView(Guid.NewGuid(), subdomain, "Hiệp hội Hòa Bình", "HB", "#0055AA", null) : null);
        }
        public bool CanManageSubdomain = true;
        public string? ShortName; public HashSet<string> Taken { get; } = [];
        public Task<TenantSubdomainView?> GetAsync(Guid tenantId, CancellationToken ct) =>
            Task.FromResult<TenantSubdomainView?>(new(tenantId, "HB-01", null, 1, ShortName, CanManageSubdomain: CanManageSubdomain));
        public Task<bool> IsTakenAsync(string subdomain, Guid exceptTenantId, CancellationToken ct) => Task.FromResult(Taken.Contains(subdomain));
        public LandingSettingsView? Landing { get; set; }
        public Task<LandingSettingsView?> GetLandingAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(Landing);
        public Task<LandingSettingsView> SaveLandingAsync(Guid tenantId, UpdateLandingSettingsRequest request, DateTimeOffset now, CancellationToken ct) =>
            Task.FromResult(new LandingSettingsView(request.Tagline, request.ShowMemberCount, request.ShowPackages, request.ShowEvents, request.ShowNews, request.ShowFeaturedMembers, 1, false));
        public Task<TenantSubdomainView> SetAsync(Guid tenantId, string? subdomain, long expectedVersion, DateTimeOffset now, CancellationToken ct)
        { Saved = (subdomain, expectedVersion); return Task.FromResult(new TenantSubdomainView(tenantId, "HB", subdomain, expectedVersion + 1)); }
    }
}
