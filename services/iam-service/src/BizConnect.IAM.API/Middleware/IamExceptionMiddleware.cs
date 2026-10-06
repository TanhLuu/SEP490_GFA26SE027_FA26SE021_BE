using BizConnect.IAM.Application.Common;

namespace BizConnect.IAM.API.Middleware;

/// <summary>Maps known failures to stable public codes and strips exception/provider details from logs and ProblemDetails.</summary>
public sealed class IamExceptionMiddleware(RequestDelegate next, ILogger<IamExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
        catch (Exception exception)
        {
            if (context.Response.HasStarted) throw;
            var error = exception as IamException;
            var status = error?.Kind switch
            {
                ErrorKind.Validation => 400,
                ErrorKind.NotFound => 404,
                ErrorKind.Conflict => 409,
                ErrorKind.Unauthorized => 401,
                ErrorKind.Forbidden => 403,
                ErrorKind.Locked => 423,
                ErrorKind.Unavailable => 503,
                _ => 500
            };
            if (error is null)
                logger.LogError("IAM request failed. ErrorType {ErrorType}; TraceId {TraceId}",
                    exception.GetType().Name, context.TraceIdentifier);
            // No exception messages, request values, SQL, or provider detail are serialized/logged.
            await Results.Problem(statusCode: status, title: status == 500 ? "An unexpected error occurred." : "The request could not be completed.",
                extensions: new Dictionary<string, object?>
                {
                    ["code"] = error?.Code ?? "INTERNAL_ERROR",
                    ["traceId"] = context.TraceIdentifier,
                    ["correlationId"] = context.Items["correlationId"]
                }).ExecuteAsync(context);
        }
    }
}
