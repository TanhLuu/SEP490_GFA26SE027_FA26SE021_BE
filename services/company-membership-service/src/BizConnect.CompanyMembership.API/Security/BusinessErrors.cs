using BizConnect.CompanyMembership.Application.Business;
using Microsoft.AspNetCore.Diagnostics;
using Npgsql;
namespace BizConnect.CompanyMembership.API.Security;

public sealed class BusinessErrors : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (BizConnect.Tenancy.TenantStorageUnavailableException.IsCause(exception))
        {
            await Results.Problem(statusCode: 503, title: "TENANT_STORAGE_UNAVAILABLE",
                detail: "Dữ liệu của hiệp hội đang được khởi tạo hoặc bảo trì. Vui lòng thử lại sau.",
                extensions: new Dictionary<string, object?> { ["code"] = "TENANT_STORAGE_UNAVAILABLE", ["traceId"] = context.TraceIdentifier }).ExecuteAsync(context);
            return true;
        }
        var error = exception as BusinessException ??
            (exception is BadHttpRequestException { StatusCode: 413 } ? new BusinessException(413, "REQUEST_TOO_LARGE") :
                exception is NpgsqlException ? new BusinessException(503, "DATABASE_UNAVAILABLE") : new BusinessException(500, "INTERNAL_ERROR"));
        var extensions = new Dictionary<string, object?> { ["code"] = error.Code, ["traceId"] = context.TraceIdentifier };
        if (error.MaxQuestionChars is { } maximum) extensions["maxQuestionChars"] = maximum;
        await Results.Problem(statusCode: error.Status, title: error.Code, extensions: extensions).ExecuteAsync(context);
        return true;
    }
}
