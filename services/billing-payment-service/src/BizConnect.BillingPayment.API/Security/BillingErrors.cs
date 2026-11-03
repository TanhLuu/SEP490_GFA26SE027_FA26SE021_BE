using BizConnect.BillingPayment.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BizConnect.BillingPayment.API.Security;
public sealed class BillingErrors : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var error = exception as BillingException;
        if (error is null && exception is NpgsqlException)
            error = new BillingException(503, "DATABASE_UNAVAILABLE");
        if (error is null)
            return false;
        context.Response.StatusCode = error.Status;
        await context.Response.WriteAsJsonAsync(new ProblemDetails { Status = error.Status, Title = error.Code, Extensions = { ["code"] = error.Code, ["traceId"] = context.TraceIdentifier } }, ct);
        return true;
    }
}
