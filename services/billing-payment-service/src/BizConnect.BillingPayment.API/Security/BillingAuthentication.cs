using BizConnect.BillingPayment.Application.Common;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BizConnect.BillingPayment.API.Security;
public sealed class BillingAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, IBillingIdentityVerifier verifier, BillingActor actor) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.ContainsKey("Authorization"))
            return AuthenticateResult.NoResult();
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header) || header.Scheme != "Bearer" || string.IsNullOrWhiteSpace(header.Parameter) || header.Parameter.Length > 8192)
            return AuthenticateResult.Fail("INVALID_BEARER");
        try
        {
            var identity = await verifier.VerifyAsync(header.Parameter, Context.RequestAborted);
            if (identity is null || identity.AccountId == Guid.Empty)
                return AuthenticateResult.Fail("INVALID_BEARER");
            actor.SetVerifiedIdentity(identity);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, identity.AccountId.ToString())], Scheme.Name)), Scheme.Name));
        }
        catch (BillingException e)when (e.Status == 503)
        {
            Context.Items["BillingIdentityUnavailable"] = e.Code;
            return AuthenticateResult.Fail("IDENTITY_UNAVAILABLE");
        }
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var unavailable = Context.Items["BillingIdentityUnavailable"] as string;
        Response.StatusCode = unavailable is null ? 401 : 503;
        if (unavailable is null)
            Response.Headers.WWWAuthenticate = "Bearer";
        await Response.WriteAsJsonAsync(new ProblemDetails { Status = Response.StatusCode, Title = unavailable ?? "UNAUTHENTICATED", Extensions = { ["code"] = unavailable ?? "UNAUTHENTICATED" } }, Context.RequestAborted);
    }
}
