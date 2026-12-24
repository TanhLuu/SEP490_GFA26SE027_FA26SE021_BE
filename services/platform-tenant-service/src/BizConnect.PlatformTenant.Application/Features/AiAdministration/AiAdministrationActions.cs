using System.Text.RegularExpressions;
using BizConnect.PlatformTenant.Application.Features.Tenants;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration;
public sealed class AiAdministrationActions(ICurrentAccount account, ITenantStore tenants, IAiAdministrationClient client)
{
    public async Task<object> ExecuteAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
    {
        if (!account.IsAuthenticated || !account.IsSuperAdmin)
            throw new ForbiddenException("Super Admin is required.");
        if (code is not null && !Regex.IsMatch(code, "^[A-Za-z0-9._:-]{1,64}$"))
            throw new ApplicationValidationException("Invalid AI code.");
        if (tenant is { } id && (id == Guid.Empty || await tenants.GetDetailsAsync(id, ct)is null))
            throw new NotFoundException("Association not found.");
        return await client.SendAsync(operation, code, tenant, body, correlation, ct);
    }
}
