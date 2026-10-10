using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace BizConnect.IAM.API.Extensions;

public sealed class AdministrationOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var controller = context.MethodInfo.DeclaringType?.Name;
        if (controller is not ("AccessInvitationsController" or "AdminAccountsController")) return;
        var action = context.MethodInfo.Name;
        foreach (var (code, description) in new[] { ("400", "Invalid token, input or scope."), ("401", "Authentication required."),
            ("403", "Permission denied, MFA_REQUIRED, INVITATION_EMAIL_MISMATCH or INVITATION_NO_LONGER_AUTHORIZED."),
            ("404", "Resource absent or outside authorized scope."), ("409", "ROLE_ALREADY_ASSIGNED, CONCURRENCY_CONFLICT, duplicate invitation/account, state conflict, LAST_SUPER_ADMIN_PROTECTED or CANNOT_CHANGE_OWN_ADMIN_STATE.") })
            operation.Responses.TryAdd(code, new OpenApiResponse { Description = description });
        if (controller == "AdminAccountsController")
        {
            var requestContract = action switch
            {
                "Suspend" or "Reactivate" or "Deactivate" => " State mutations require the current version only; no user-entered reason.",
                "Revoke" => " Force session revocation requires a nonempty audit reason; no version check.",
                _ => ""
            };
            operation.Description = "Authenticated PLATFORM authorization: " + (action is "List" or "Get" ? "iam.accounts.read" : action == "Revoke" ? "iam.sessions.force_revoke" : "iam.accounts.manage") + ". Administrative MFA applies. No password/secret access." + requestContract;
        }
        else
        {
            operation.Description = action switch
            {
                "Inspect" => "Anonymous, high-entropy invitation token required. Returns minimal usable invitation metadata; no email enumeration.",
                "Register" => "Anonymous, single-use invitation token required. Email/role/scope are fixed by invitation; existing passwords cannot be overwritten. Returns no login token.",
                "Accept" => "Authenticated ACTIVE verified account with matching invitation email and zero active roles. Association Staff only. Revalidates inviter authority and atomically consumes invitation/creates the sole custom assignment; existing roles cause ROLE_ALREADY_ASSIGNED.",
                "Get" or "List" => "Authenticated iam.access_invitations.read in explicit TENANT/UNIT target scope. Association Staff only, never Company membership. Scoped pagination and IDOR protection.",
                _ => "Authenticated iam.access_invitations.manage in target scope. Create/resend also require iam.role_assignments.manage and delegation of every custom-role permission at owner/target. Resend/cancel require version."
            };
            if (action is "Inspect" or "Register" or "Accept") operation.Responses.TryAdd("429", new OpenApiResponse { Description = "RATE_LIMITED." });
        }
    }
}
