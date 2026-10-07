using System.Security.Claims;
using System.Text;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CommunityEvent.API;

public static class Foundation
{
    public static IServiceCollection AddSecurity(this IServiceCollection services, IConfiguration config)
    {
        var issuer = config["Jwt:Issuer"];
        var audience = config["Jwt:Audience"];
        var signingKey = config["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) ||
            string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
            throw new InvalidOperationException("Configure Jwt:Issuer, Jwt:Audience and a Jwt:SigningKey of at least 32 bytes.");
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = issuer,
                ValidateAudience = true,
                ValidAudience = audience,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = "sub",
                RoleClaimType = "role"
            };
        });
        services.AddAuthorization(options =>
            options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentActor>(sp => new ClaimsCurrentActor(
            sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.User ?? new ClaimsPrincipal()));
        return services;
    }
}

public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title) = exception switch
        {
            ArgumentException or System.Text.Json.JsonException => (400, "Invalid request"),
            UnauthenticatedException => (401, "Authentication required"),
            ForbiddenException => (403, "Access denied"),
            NotFoundException => (404, "Resource not found"),
            ConflictException or DbUpdateConcurrencyException or Domain.Content.ContentStateException => (409, "Conflict"),
            Domain.Surveys.SurveyStateException => (409, "Conflict"),
            Domain.Voting.VotingStateException => (409, "Conflict"),
            Domain.Events.EventStateException => (409, "Conflict"),
            DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: "23505" } } => (409, "Conflict"),
            ExternalDependencyUnavailableException => (503, "External dependency unavailable"),
            _ => (500, "An unexpected error occurred")
        };
        // Do not log exception messages, tokens or request bodies.
        logger.LogWarning("Request failed with status {Status}; trace {TraceId}", status, context.TraceIdentifier);
        context.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = status, Title = title }
        });
    }
}

public sealed class DatabaseReadiness(CommunityEventDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            // Verify the Phase 1 schema is accessible, not merely an open TCP connection.
            await db.InboxMessages.AsNoTracking().Select(x => x.EventId).Take(1).ToListAsync(cancellationToken);
            await db.OutboxMessages.AsNoTracking().Select(x => x.EventId).Take(1).ToListAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("CommunityEvent persistence is unavailable.");
        }
    }
}
