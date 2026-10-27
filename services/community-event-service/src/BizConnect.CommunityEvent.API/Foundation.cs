using System.Security.Claims;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BizConnect.CommunityEvent.API;

public static class Foundation
{
    public static IServiceCollection AddSecurity(this IServiceCollection services, IConfiguration config)
    {
        services.AddIamAuthentication(config);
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
        var storageUnavailable = BizConnect.Tenancy.TenantStorageUnavailableException.IsCause(exception);
        var (status, title) = storageUnavailable ? (503, "TENANT_STORAGE_UNAVAILABLE") : exception switch
        {
            BizConnect.Storage.PrivateFileException file => (file.Status, file.Code),
            Domain.InputValidationException validation => (400, validation.Code),
            ArgumentException or System.Text.Json.JsonException => (400, "Invalid request"),
            UnauthenticatedException => (401, "Authentication required"),
            ForbiddenException => (403, "Access denied"),
            NotFoundException => (404, "Resource not found"),
            Application.Events.EventQuotaExceededException => (409, "Monthly event quota exceeded"),
            ConflictException or DbUpdateConcurrencyException or Domain.Content.ContentStateException => (409, "Conflict"),
            Domain.Surveys.SurveyStateException => (409, "Conflict"),
            Domain.Voting.VotingStateException => (409, "Conflict"),
            Domain.Events.EventStateException => (409, "Conflict"),
            Application.Events.EventPaymentConflictException failure => (409, failure.Code),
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
            ProblemDetails = new ProblemDetails { Status = status, Title = title,
                Detail = storageUnavailable ? "Dữ liệu của hiệp hội đang được khởi tạo hoặc bảo trì. Vui lòng thử lại sau."
                    : exception is Application.Events.EventPaymentConflictException { Code: "EVENT_PAYMENT_ALREADY_COLLECTED" }
                    ? "Sự kiện đã có khoản phí được thanh toán nên không thể hủy." : null,
                Extensions = storageUnavailable ? new Dictionary<string, object?> { ["code"] = "TENANT_STORAGE_UNAVAILABLE" }
                    : exception is BizConnect.Storage.PrivateFileException fileError
                    ? new Dictionary<string, object?> { ["code"] = fileError.Code }
                    : exception is Domain.InputValidationException invalid
                    ? new Dictionary<string, object?> { ["code"] = invalid.Code, ["field"] = invalid.Field }
                    : exception is Application.Events.EventQuotaExceededException
                    ? new Dictionary<string, object?> { ["code"] = "EVENT_QUOTA_EXCEEDED" }
                    : exception is Application.Events.EventPaymentConflictException payment
                        ? new Dictionary<string, object?> { ["code"] = payment.Code } : [] }
        });
    }
}

public sealed class DatabaseReadiness(CommunityEventDbContext db, BizConnect.Tenancy.TenantSchemaSettings storage,
    BizConnect.Tenancy.TenantSchemaRegistry registry, BizConnect.Tenancy.TenantSchemaProvisioner provisioner) : IHealthCheck
{

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            // Verify the Phase 1 schema is accessible, not merely an open TCP connection.
            await db.InboxMessages.AsNoTracking().Select(x => x.EventId).Take(1).ToListAsync(cancellationToken);
            await db.OutboxMessages.AsNoTracking().Select(x => x.EventId).Take(1).ToListAsync(cancellationToken);
            // A READY association schema missing a migration of this build would fail its requests: report it.
            if (await BizConnect.Tenancy.TenantSchemaHealth.BehindAsync(storage, registry, provisioner, cancellationToken) is { } behind)
                return HealthCheckResult.Unhealthy(behind);
            return HealthCheckResult.Healthy();
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("CommunityEvent persistence is unavailable.");
        }
    }
}
