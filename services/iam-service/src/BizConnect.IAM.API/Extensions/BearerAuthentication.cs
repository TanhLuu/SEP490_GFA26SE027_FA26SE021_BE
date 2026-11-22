using System.Security.Claims;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.IAM.API.Extensions;

public sealed class CurrentAccount(IHttpContextAccessor accessor) : ICurrentAccount
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true &&
        Guid.TryParse(Principal.FindFirstValue("sub"), out _) && Guid.TryParse(Principal.FindFirstValue("sid"), out _);
    public Guid AccountId => IsAuthenticated ? Guid.Parse(Principal!.FindFirstValue("sub")!) : throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
    public Guid SessionId => IsAuthenticated ? Guid.Parse(Principal!.FindFirstValue("sid")!) : throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
}
public sealed class ConfigureBearer(JwtOptions jwt, IRsaSigningKeys keys, TimeProvider clock) : IConfigureNamedOptions<JwtBearerOptions>
{
    public void Configure(JwtBearerOptions options) => Configure(JwtBearerDefaults.AuthenticationScheme, options);
    public void Configure(string? name, JwtBearerOptions options)
    {
        if (name != JwtBearerDefaults.AuthenticationScheme) return;
        options.MapInboundClaims = false;
        options.SaveToken = false;
        options.IncludeErrorDetails = false;
        options.EventsType = typeof(SessionBearerEvents);
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true, ValidIssuer = jwt.Issuer, ValidateAudience = true, ValidAudience = jwt.Audience,
            RequireSignedTokens = true, ValidateIssuerSigningKey = true, ValidateLifetime = true, RequireExpirationTime = true,
            ValidAlgorithms = new[] { SecurityAlgorithms.RsaSha256 }, ClockSkew = jwt.ClockSkew,
            IssuerSigningKeyResolver = (_, _, kid, _) => kid == jwt.KeyId ? new[] { keys.PublicKey } : Array.Empty<SecurityKey>(),
            // Use the same injectable clock for issuance, DB expiry and cryptographic lifetime tests.
            LifetimeValidator = (nbf, exp, _, p) => exp is not null && nbf is not null && nbf <= exp &&
                nbf <= clock.GetUtcNow().UtcDateTime + p.ClockSkew && exp > clock.GetUtcNow().UtcDateTime - p.ClockSkew
        };
    }
}
public sealed class SessionBearerEvents(ISessionAccessValidator validator) : JwtBearerEvents
{
    public override async Task TokenValidated(TokenValidatedContext context)
    {
        try
        {
            var principal = context.Principal!;
            if (!Guid.TryParse(principal.FindFirstValue("sub"), out var account) ||
                !Guid.TryParse(principal.FindFirstValue("sid"), out var session) ||
                !Guid.TryParse(principal.FindFirstValue("sst"), out var stamp) ||
                !await validator.ValidateAsync(account, session, stamp, context.HttpContext.RequestAborted, principal.FindFirstValue("mfa") == "true"))
                context.Fail("Invalid authentication.");
        }
        catch (OperationCanceledException) { context.Fail("Request canceled."); }
        catch (Exception ex) { context.Fail(ex.Message); }
    }
    public override async Task Challenge(JwtBearerChallengeContext context)
    {
        if (context.Response.HasStarted) return;
        context.HandleResponse();
        context.Response.Headers.WWWAuthenticate = "Bearer";
        try
        {
            await Results.Problem(statusCode: 401, title: "Authentication required.",
                extensions: new Dictionary<string, object?> { ["code"] = "UNAUTHORIZED", ["traceId"] = context.HttpContext.TraceIdentifier })
                .ExecuteAsync(context.HttpContext);
        }
        catch { }
    }
}
public sealed class BearerOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        if (!metadata.OfType<IAuthorizeData>().Any() || metadata.OfType<IAllowAnonymous>().Any()) return;
        operation.Security = new List<OpenApiSecurityRequirement> { new()
        {
            [new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }] = Array.Empty<string>()
        } };
    }
}
