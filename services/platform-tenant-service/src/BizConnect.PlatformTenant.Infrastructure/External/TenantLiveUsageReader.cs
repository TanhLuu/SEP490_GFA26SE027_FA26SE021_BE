using BizConnect.PlatformTenant.Application.Features.TenantUsage;
using System.Text.Json;

using BizConnect.PlatformTenant.Application.Features.AiAdministration;

namespace BizConnect.PlatformTenant.Infrastructure.External;
public sealed class TenantLiveUsageReader(PlatformMachineClient company, IAiAdministrationClient ai) : ITenantLiveUsageReader
{
    public async Task<TenantLiveUsage> ReadAsync(Guid tenant, CancellationToken ct)
    {
        var json = await company.SendAsync("Company", HttpMethod.Get, $"api/internal/tenant-usage/{tenant:D}", tenant, AssociationDocumentRequirementsClient.CompanyReadScope, null, ct);
        var result = json.Deserialize<TenantLiveUsage>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (result is null || result.TenantId != tenant || result.ActiveMembers < 0 || result.ReservedMembers < 0 || result.ChatQuestionsUsed < 0)
            throw new AiAdministrationFailure(503, "AI_USAGE_UNAVAILABLE");
        return result;
    }

    public async Task<AiTenantUsage> AnalysesAsync(Guid tenant, CancellationToken ct) => (AiTenantUsage)await ai.SendAsync(AiAdminOperation.TenantUsage, null, tenant, null, Guid.NewGuid().ToString("D"), ct);
}
