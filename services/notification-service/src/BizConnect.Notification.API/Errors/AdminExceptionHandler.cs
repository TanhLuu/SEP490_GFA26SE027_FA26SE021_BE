using BizConnect.Notification.Application.Administration;
using Microsoft.AspNetCore.Diagnostics;

namespace BizConnect.Notification.API.Errors;

public sealed class AdminExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (BizConnect.Tenancy.TenantStorageUnavailableException.IsCause(exception))
        {
            context.Response.StatusCode = 503;
            return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context,
                ProblemDetails = new() { Status = 503, Title = "TENANT_STORAGE_UNAVAILABLE",
                    Detail = "Dữ liệu của hiệp hội đang được khởi tạo hoặc bảo trì. Vui lòng thử lại sau.",
                    Extensions = { ["code"] = "TENANT_STORAGE_UNAVAILABLE" } } });
        }
        var error = exception as AdminFault;
        context.Response.StatusCode = error?.Status ?? 500;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context,
            ProblemDetails = new() { Status = context.Response.StatusCode, Title = error?.Code ?? "INTERNAL_ERROR",
                Extensions = { ["code"] = error?.Code ?? "INTERNAL_ERROR" } } });
    }
}
