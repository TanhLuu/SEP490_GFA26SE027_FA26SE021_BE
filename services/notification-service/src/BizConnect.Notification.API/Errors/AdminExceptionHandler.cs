using BizConnect.Notification.Application.Administration;
using Microsoft.AspNetCore.Diagnostics;

namespace BizConnect.Notification.API.Errors;

public sealed class AdminExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var error = exception as AdminFault;
        context.Response.StatusCode = error?.Status ?? 500;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context,
            ProblemDetails = new() { Status = context.Response.StatusCode, Title = error?.Code ?? "INTERNAL_ERROR",
                Extensions = { ["code"] = error?.Code ?? "INTERNAL_ERROR" } } });
    }
}
