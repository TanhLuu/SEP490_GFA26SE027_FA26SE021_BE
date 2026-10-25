using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Integration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

/// <summary>Super Admin view of an association's data storage in each service that keeps it in its own schema.</summary>
[ApiController]
[Route("api/admin/tenants/{tenantId:guid}/storage")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminTenantStorageController(ITenantStorageProvisioner storage) : ControllerBase
{
    public sealed record TenantStorageResponse(Guid TenantId, bool Ready, IReadOnlyList<TenantStorageServiceStatus> Services);

    /// <summary>Reads each service's state; nothing is created.</summary>
    [HttpGet]
    public async Task<TenantStorageResponse> Get(Guid tenantId, CancellationToken ct) => ToResponse(tenantId, await storage.StatusAsync(tenantId, ct));

    /// <summary>Retries making the storage ready in every enabled service (idempotent), then reports each state. An
    /// association whose payment is verified is activated by the integration worker once every service is ready.</summary>
    [HttpPost("ensure")]
    public async Task<TenantStorageResponse> Ensure(Guid tenantId, CancellationToken ct)
    {
        try { await storage.EnsureReadyAsync(tenantId, ct); }
        catch (HttpRequestException) { }   // The per-service states below say which one is not ready.
        return ToResponse(tenantId, await storage.StatusAsync(tenantId, ct));
    }

    private static TenantStorageResponse ToResponse(Guid tenantId, IReadOnlyList<TenantStorageServiceStatus> services) =>
        new(tenantId, services.All(s => s.Status is "READY" or "SHARED" or "DISABLED"), services);
}
