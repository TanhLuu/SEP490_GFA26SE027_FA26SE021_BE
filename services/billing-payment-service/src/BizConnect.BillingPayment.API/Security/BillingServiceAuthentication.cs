using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BizConnect.BillingPayment.API.Security;

public sealed class BillingServiceAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    IBillingServiceIdentityVerifier verifier, BillingServiceActor actor) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "BillingService";
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.ContainsKey("Authorization")) return AuthenticateResult.NoResult();
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header) || header.Scheme != "Bearer" ||
            string.IsNullOrWhiteSpace(header.Parameter) || header.Parameter.Length > 8192) return AuthenticateResult.Fail("INVALID_SERVICE_BEARER");
        try
        {
            var identity = await verifier.VerifyAsync(header.Parameter, Context.RequestAborted);
            if (identity is null || string.IsNullOrWhiteSpace(identity.ServiceName)) return AuthenticateResult.Fail("INVALID_SERVICE_BEARER");
            actor.SetVerifiedIdentity(identity);
            return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, identity.ServiceName)], Scheme.Name)), Scheme.Name));
        }
        catch (BillingException error) when (error.Status == 503)
        { Context.Items["BillingServiceUnavailable"] = error.Code; return AuthenticateResult.Fail("SERVICE_AUTHENTICATION_UNAVAILABLE"); }
    }
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var code = Context.Items["BillingServiceUnavailable"] as string;
        Response.StatusCode = code is null ? 401 : 503;
        if (code is null) Response.Headers.WWWAuthenticate = "Bearer";
        await Response.WriteAsJsonAsync(new ProblemDetails { Status = Response.StatusCode, Title = code ?? "UNAUTHENTICATED_SERVICE",
            Extensions = { ["code"] = code ?? "UNAUTHENTICATED_SERVICE" } }, Context.RequestAborted);
    }
}
