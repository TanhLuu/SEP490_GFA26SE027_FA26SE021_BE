using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.TenantSites;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class TenantSiteStore(PlatformTenantDbContext db) : ITenantSiteStore
{
    private static LandingSettingsView View(TenantLandingSettings s) =>
        new(s.Tagline, s.ShowMemberCount, s.ShowPackages, s.ShowEvents, s.ShowNews, s.ShowFeaturedMembers, s.Version, false);

    public async Task<TenantSiteView?> FindActiveAsync(string subdomain, CancellationToken ct)
    {
        var site = await db.Tenants.AsNoTracking().Where(x => x.Subdomain == subdomain && x.Status == TenantStatus.ACTIVE)
            .Select(x => new TenantSiteView(x.TenantId, x.Subdomain!, x.Profile != null ? x.Profile.DisplayName : x.LegalName,
                x.Profile != null ? x.Profile.ShortName : null, x.Branding != null ? x.Branding.PrimaryColor : null,
                x.Branding != null ? x.Branding.SecondaryColor : null, x.Profile != null ? x.Profile.Description : null,
                x.Profile != null ? x.Profile.ContactEmail : null,
                x.Profile != null ? x.Profile.ContactPhone : null, x.Profile != null ? x.Profile.AddressText : null, null,
                x.Branding != null && x.Branding.LogoObjectKey != null && x.Branding.LogoChecksum != null
                    ? "/platform-tenant/api/public/tenant-sites/" + x.Subdomain + "/logo?v=" + x.Branding.LogoChecksum : null,
                x.Branding != null && x.Branding.FaviconObjectKey != null && x.Branding.FaviconChecksum != null
                    ? "/platform-tenant/api/public/tenant-sites/" + x.Subdomain + "/favicon?v=" + x.Branding.FaviconChecksum : null))
            .SingleOrDefaultAsync(ct);
        return site is null ? null : site with { Landing = await GetLandingAsync(site.TenantId, ct) };
    }

    public Task<TenantSubdomainView?> GetAsync(Guid tenantId, CancellationToken ct) =>
        db.Tenants.AsNoTracking().Where(x => x.TenantId == tenantId)
            .Select(x => new TenantSubdomainView(x.TenantId, x.TenantCode, x.Subdomain, x.Version,
                x.Profile != null ? x.Profile.ShortName : null, null,
                x.Status == TenantStatus.ACTIVE && x.ProvisionedAt != null && x.ActivatedAt != null)).SingleOrDefaultAsync(ct);

    public Task<bool> IsTakenAsync(string subdomain, Guid exceptTenantId, CancellationToken ct) =>
        db.Tenants.AnyAsync(x => x.Subdomain == subdomain && x.TenantId != exceptTenantId, ct);

    public async Task<TenantSubdomainView> SetAsync(Guid tenantId, string? subdomain, long expectedVersion, DateTimeOffset now, CancellationToken ct)
    {
        var tenant = await db.Tenants.SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        if (tenant.Version != expectedVersion) throw new ConflictException("Hiệp hội vừa được cập nhật. Hãy tải lại rồi thử lại.");
        if (!tenant.CanManageSubdomain())
            throw new ConflictException("Chỉ được tạo hoặc thay đổi subdomain sau khi hiệp hội hoàn tất khởi tạo và đang hoạt động.");
        if (subdomain is not null && await db.Tenants.AnyAsync(x => x.Subdomain == subdomain && x.TenantId != tenantId, ct))
            throw new ConflictException("Subdomain đã được hiệp hội khác sử dụng.");
        tenant.ChangeSubdomain(subdomain, now);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException error) { throw new ConflictException("Hiệp hội vừa được cập nhật. Hãy tải lại rồi thử lại.", error); }
        catch (DbUpdateException error) { throw new ConflictException("Subdomain đã được hiệp hội khác sử dụng.", error); }
        return new(tenant.TenantId, tenant.TenantCode, tenant.Subdomain, tenant.Version, CanManageSubdomain: tenant.CanManageSubdomain());
    }

    public async Task<LandingSettingsView?> GetLandingAsync(Guid tenantId, CancellationToken ct)
    {
        var settings = await db.TenantLandingSettings.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        return settings is null ? null : View(settings);
    }

    public async Task<LandingSettingsView> SaveLandingAsync(Guid tenantId, UpdateLandingSettingsRequest request, DateTimeOffset now, CancellationToken ct)
    {
        if (!await db.Tenants.AnyAsync(x => x.TenantId == tenantId, ct)) throw new NotFoundException($"Tenant '{tenantId}' was not found.");
        var settings = await db.TenantLandingSettings.SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        // First save starts the association's own settings; afterwards the caller must hold the current version.
        if (settings is null)
        {
            if (request.ExpectedVersion is not null) throw new ConflictException("Cài đặt trang giới thiệu vừa thay đổi. Hãy tải lại rồi thử lại.");
            settings = TenantLandingSettings.Create(tenantId);
            db.TenantLandingSettings.Add(settings);
        }
        else if (request.ExpectedVersion != settings.Version)
        {
            throw new ConflictException("Cài đặt trang giới thiệu vừa thay đổi. Hãy tải lại rồi thử lại.");
        }
        settings.Change(request.Tagline, request.ShowMemberCount, request.ShowPackages, request.ShowEvents, request.ShowNews,
            request.ShowFeaturedMembers, now);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException error) { throw new ConflictException("Cài đặt trang giới thiệu vừa thay đổi. Hãy tải lại rồi thử lại.", error); }
        return View(settings);
    }
}

public sealed class ConfiguredTenantSiteSettings(IConfiguration configuration) : ITenantSiteSettings
{
    public IReadOnlySet<string> ReservedSubdomains { get; } =
        (configuration.GetSection("TenantSites:ReservedSubdomains").Get<string[]>() ?? [])
            .Select(x => x.Trim().ToLowerInvariant()).Where(x => x.Length > 0).ToHashSet(StringComparer.Ordinal);

    public LandingSettingsView LandingDefaults { get; } = new(null,
        configuration.GetValue("TenantSites:LandingDefaults:ShowMemberCount", false),
        configuration.GetValue("TenantSites:LandingDefaults:ShowPackages", false),
        configuration.GetValue("TenantSites:LandingDefaults:ShowEvents", false),
        configuration.GetValue("TenantSites:LandingDefaults:ShowNews", false),
        configuration.GetValue("TenantSites:LandingDefaults:ShowFeaturedMembers", false), 0, true);
}
