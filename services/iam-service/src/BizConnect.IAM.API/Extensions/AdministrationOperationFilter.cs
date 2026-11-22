using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.IAM.API.Extensions;

public sealed class AdministrationOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType?.Name != "AdminAccountsController") return;
        var action = context.MethodInfo.Name;
        foreach (var (code, description) in new[] { ("400", "Invalid input or scope."), ("401", "Authentication required."),
            ("403", "Permission denied or MFA_REQUIRED."), ("404", "Resource absent or outside authorized scope."),
            ("409", "CONCURRENCY_CONFLICT, state conflict, LAST_SUPER_ADMIN_PROTECTED or CANNOT_CHANGE_OWN_ADMIN_STATE.") })
            operation.Responses.TryAdd(code, new OpenApiResponse { Description = description });
        var requestContract = action switch
        {
            "Suspend" or "Reactivate" or "Deactivate" => " State mutations require the current version only; no user-entered reason.",
            "Revoke" => " Force session revocation requires a nonempty audit reason; no version check.",
            _ => ""
        };
        operation.Description = "Authenticated PLATFORM authorization: " + (action is "List" or "Get" ? "iam.accounts.read" : action == "Revoke" ? "iam.sessions.force_revoke" : "iam.accounts.manage") + ". Administrative MFA applies. No password/secret access." + requestContract;
    }
}
