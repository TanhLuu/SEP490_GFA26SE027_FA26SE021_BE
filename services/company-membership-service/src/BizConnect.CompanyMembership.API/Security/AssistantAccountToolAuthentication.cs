using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Infrastructure.External;
namespace BizConnect.CompanyMembership.API.Security;
public sealed class AssistantAccountToolAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, AiAssistantAccountTickets tickets) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "AssistantAccountTool";
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var value = Request.Headers["X-Assistant-Account-Grant"].ToString();
        if (string.IsNullOrWhiteSpace(value))
            return AuthenticateResult.NoResult();
        try
        {
            var scope = await tickets.VerifyAsync(value);
            var identity = new ClaimsIdentity([new("tenant_id", scope.TenantId.ToString("D")), new("actor_id", scope.ActorId.ToString("D")), new("company_id", scope.CompanyId.ToString("D")), new("scope", "assistant.account.read")], SchemeName);
            return AuthenticateResult.Success(new(new ClaimsPrincipal(identity), SchemeName));
        }
        catch (BusinessException)
        {
            return AuthenticateResult.Fail("Invalid owner read capability.");
        }
    }
}
