using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.UnitTests.Common;

public sealed class FakePlatformLists : IPlatformListStore
{
    public List<Tenant> Tenants { get; } = [TestData.Tenant()];
    public List<SupportRequest> Support { get; } = [];
    public int Reads { get; private set; }
    public List<Guid> RegistrationAccounts { get; } = [];
    public Task<PagedResponse<AssociationRegistrationListItemResponse>> GetMyRegistrationsAsync(Guid account, int page, int size, CancellationToken ct) { RegistrationAccounts.Add(account); return Task.FromResult(Page<AssociationRegistrationListItemResponse>([], page, size)); }
    public Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenant, int page, int size, CancellationToken ct, SupportRequestFilter? filter = null)
    {
        Reads++;
        return Task.FromResult(Page(Support.Where(s => tenant is null || s.TenantId == tenant).Select(View).ToArray(), page, size));
    }
    public Task<PagedResponse<SupportRequestListItemResponse>> GetCompanySupportRequestsAsync(Guid company, int page, int size, CancellationToken ct)
    {
        Reads++;
        return Task.FromResult(Page(Support.Where(s => s.RequesterCompanyId == company).Select(View).ToArray(), page, size));
    }
    public Task<AssociationColorsResponse?> GetAssociationColorsAsync(Guid tenant, CancellationToken ct)
    {
        Reads++;
        var row = Tenants.SingleOrDefault(t => t.TenantId == tenant && t.Status == TenantStatus.ACTIVE);
        return Task.FromResult(row is null ? null : new AssociationColorsResponse(tenant, row.Branding?.PrimaryColor, row.Branding?.SecondaryColor, row.Profile?.DisplayName, row.Subdomain));
    }
    public Task<PagedResponse<AssociationDirectoryItemResponse>> GetAssociationDirectoryAsync(string? search, int page, int size, CancellationToken ct)
    {
        Reads++;
        var rows = Tenants.Where(t => t.Status == TenantStatus.ACTIVE && (string.IsNullOrWhiteSpace(search) || t.Profile!.DisplayName.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))).OrderBy(t => t.Profile!.DisplayName).Select(t => new AssociationDirectoryItemResponse(t.TenantId, t.Profile!.DisplayName, t.Profile.ShortName)).ToArray();
        return Task.FromResult(Page(rows, page, size));
    }
    public Task<bool> TenantExistsAsync(Guid id, CancellationToken ct) => Task.FromResult(Tenants.Any(t => t.TenantId == id));
    private static SupportRequestListItemResponse View(SupportRequest s) => new(s.SupportRequestId, s.TenantId, s.Subject, s.Status, s.CreatedAt, s.ResolvedAt, s.RequesterCompanyId, s.RecipientTenantId, null);
    private static PagedResponse<T> Page<T>(T[] rows, int page, int size) => new(rows.Skip((page - 1) * size).Take(size).ToArray(), page, size, rows.Length, (int)Math.Ceiling(rows.Length / (double)size));
}
