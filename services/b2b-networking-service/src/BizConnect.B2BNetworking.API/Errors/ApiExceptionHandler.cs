using BizConnect.B2BNetworking.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Errors;

public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var failure = exception as RequestFailure;
        var status = failure?.Status ?? 500;
        var code = failure?.Code ?? "UNEXPECTED_ERROR";
        // Never pass exception objects, SQL, credentials or payloads to application logs.
        logger.LogWarning("Request failed {Code} {TraceId}", code, context.TraceIdentifier);
        context.Response.StatusCode = status;
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = code,
                Extensions = { ["code"] = code, ["traceId"] = context.TraceIdentifier }
            }
        });
        return true;
    }
}

