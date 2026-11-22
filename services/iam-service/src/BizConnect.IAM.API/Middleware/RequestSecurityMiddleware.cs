using BizConnect.IAM.Application.Abstractions;

namespace BizConnect.IAM.API.Middleware;

/// <summary>Bounds untrusted tracing input and disables caching of identity responses, including failures.</summary>
public sealed class RequestSecurityMiddleware(RequestDelegate next, ILogger<RequestSecurityMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext http, IntegrationContext integration)
    {
        var value = http.Request.Headers["X-Correlation-ID"].ToString();
        integration.CorrelationId = IntegrationContext.IsSafe(value) ? value : Guid.NewGuid().ToString("N");
        http.Items["correlationId"] = integration.CorrelationId;
        http.Response.OnStarting(() =>
        {
            http.Response.Headers["X-Correlation-ID"] = integration.CorrelationId;
            http.Response.Headers["Cache-Control"] = "no-store";
            http.Response.Headers["Pragma"] = "no-cache";
            http.Response.Headers["X-Content-Type-Options"] = "nosniff";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";
            return Task.CompletedTask;
        });
        // No body, query string, token header, or exception is included in this scope.
        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = integration.CorrelationId }))
            await next(http);
    }
}
