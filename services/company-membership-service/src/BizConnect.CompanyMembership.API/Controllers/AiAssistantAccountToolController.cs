using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using System.Security.Claims;
using BizConnect.CompanyMembership.API.Security;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize(AuthenticationSchemes=AssistantAccountToolAuthentication.SchemeName), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AiAssistantAccountToolController(AiAssistantAccountReader reader) : ControllerBase
{
    // A narrow signed capability, not an end-user login or a role impersonation.
    // There are no user-supplied IDs, URLs, query expressions or mutation commands.
    [HttpPost("api/internal/assistant/account-context")]
    public async Task<ActionResult<AiAssistantAccountSnapshot>> Read(CancellationToken ct)
    {
        var tenant=Guid.Parse(User.FindFirstValue("tenant_id")!);
        var actor=Guid.Parse(User.FindFirstValue("actor_id")!);
        var company=Guid.Parse(User.FindFirstValue("company_id")!);
        var snapshot = await reader.ReadAsync(tenant, actor, new AiAssistantOwnerScope(company), ct);
        return new JsonResult(snapshot, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower });
    }
}
