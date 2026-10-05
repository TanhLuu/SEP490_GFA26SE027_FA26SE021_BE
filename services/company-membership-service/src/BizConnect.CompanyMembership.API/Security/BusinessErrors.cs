using BizConnect.CompanyMembership.Application.Business;
using Microsoft.AspNetCore.Diagnostics;
using Npgsql;
namespace BizConnect.CompanyMembership.API.Security;

public sealed class BusinessErrors : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var error = exception as BusinessException ??
            (exception is BadHttpRequestException { StatusCode: 413 } ? new BusinessException(413, "REQUEST_TOO_LARGE") :
                exception is NpgsqlException ? new BusinessException(503, "DATABASE_UNAVAILABLE") : new BusinessException(500, "INTERNAL_ERROR"));
        await Results.Problem(statusCode: error.Status, title: error.Code, extensions: new Dictionary<string, object?>
        { ["code"] = error.Code, ["traceId"] = context.TraceIdentifier }).ExecuteAsync(context);
        return true;
    }
}
