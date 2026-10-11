using System.Text.Json;
using BizConnect.PlatformTenant.Application.AiAdministration;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class AiAdministrationDeletionGuard(PlatformTenantDbContext database) : IAiAdministrationDeletionGuard
{
    public async Task<bool> IsReferencedAsync(string providerCode, string? modelCode, CancellationToken ct)
    {
        // Purchased and historical versions are immutable: do not leave dangling policy references.
        var policies = await database.PlanVersions.AsNoTracking().Where(v => v.AiModelPolicyJson != null)
            .Select(v => v.AiModelPolicyJson!).ToListAsync(ct);
        return policies.Any(json => (JsonSerializer.Deserialize<PlanAiModel[]>(json) ?? [])
            .Any(model => model.ProviderCode == providerCode && (modelCode is null || model.ModelCode == modelCode)));
    }
}
