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
            ("404", "Resource absent or outside the authorized scope."), ("409", "Duplicate or CONCURRENCY_CONFLICT.") })
            operation.Responses.TryAdd(code, new OpenApiResponse { Description = description });
        operation.Description = "Scopes are checked against current database assignments, role permissions and session MFA. Role ownership and assignment targets are distinct. No role claims are trusted from JWTs.";
    }
}
