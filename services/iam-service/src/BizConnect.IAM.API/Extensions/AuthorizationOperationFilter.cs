using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.IAM.API.Extensions;

public sealed class AuthorizationOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType?.Name is not ("RolesController" or "RoleAssignmentsController" or "PermissionsController" or "EffectivePermissionsController")) return;
        foreach (var (code, description) in new[] { ("400", "Invalid request, scope or permission list."),
            ("401", "Authentication required."), ("403", "Permission denied or MFA_REQUIRED."),
            ("404", "Resource absent or outside the authorized scope."), ("409", "ROLE_ALREADY_ASSIGNED, duplicate role code or CONCURRENCY_CONFLICT.") })
            operation.Responses.TryAdd(code, new OpenApiResponse { Description = description });
        operation.Description = "One ACTIVE assignment per account globally. CUSTOM roles belong only to TENANT and target that TENANT or an authoritatively validated UNIT. Only SYSTEM SUPER_ADMIN (any Tenant) and ASSOCIATION_ADMIN (own Tenant) may write role definitions or RolePermission mappings through live scoped permissions and MFA. CUSTOM staff cannot do so, including with legacy management mappings; delegated Association managers may manage staff assignments/invitations within scope. BUSINESS_OWNER has no custom RBAC or IAM staff management. SYSTEM grants use trusted integration only. No JWT role claims are trusted.";
    }
}
