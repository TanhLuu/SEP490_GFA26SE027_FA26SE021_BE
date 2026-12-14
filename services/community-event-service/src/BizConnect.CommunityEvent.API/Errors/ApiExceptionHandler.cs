using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.CommunityEvent.API.Errors;
public sealed class ApiExceptionHandler(IProblemDetailsService problems, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var storageUnavailable = BizConnect.Tenancy.TenantStorageUnavailableException.IsCause(exception);
        var(status, title) = storageUnavailable ? (503, "TENANT_STORAGE_UNAVAILABLE") : exception switch
        {
            BizConnect.Storage.PrivateFileException file => (file.Status, file.Code),
            Domain.Exceptions.InputValidationException validation => (400, validation.Code),
            ArgumentException or System.Text.Json.JsonException => (400, "Invalid request"),
            UnauthenticatedException => (401, "Authentication required"),
            ForbiddenException => (403, "Access denied"),
            NotFoundException => (404, "Resource not found"),
            Application.Features.Events.EventQuotaExceededException => (409, "Monthly event quota exceeded"),
            ConflictException or DbUpdateConcurrencyException or Domain.Exceptions.ContentStateException => (409, "Conflict"),
            Domain.Exceptions.SurveyStateException => (409, "Conflict"),
            Domain.Exceptions.VotingStateException => (409, "Conflict"),
            Domain.Exceptions.EventStateException => (409, "Conflict"),
            Application.Features.Events.EventPaymentConflictException failure => (409, failure.Code),
            Application.Features.Events.EventFeeRefundException refund => (refund.Status, refund.Code),
            DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: "23505" } } => (409, "Conflict"),
            ExternalDependencyUnavailableException => (503, "External dependency unavailable"),
            _ => (500, "An unexpected error occurred")};
        // Do not log exception messages, tokens or request bodies.
        logger.LogWarning("Request failed with status {Status}; trace {TraceId}", status, context.TraceIdentifier);
        context.Response.StatusCode = status;
        if (exception is ForbiddenException { Code: { } code })
            return await problems.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails
                {
                    Status = status,
                    Title = code,
                    Extensions = new Dictionary<string, object?> { ["code"] = code }
                }
            });
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = new ProblemDetails { Status = status, Title = title, Detail = storageUnavailable ? "Dữ liệu của hiệp hội đang được khởi tạo hoặc bảo trì. Vui lòng thử lại sau." : exception is Application.Features.Events.EventPaymentConflictException { Code: "EVENT_PAYMENT_ALREADY_COLLECTED" } ? "Sự kiện đã có khoản phí được thanh toán nên không thể hủy." : null, Extensions = storageUnavailable ? new Dictionary<string, object?> { ["code"] = "TENANT_STORAGE_UNAVAILABLE" } : exception is BizConnect.Storage.PrivateFileException fileError ? new Dictionary<string, object?> { ["code"] = fileError.Code } : exception is Domain.Exceptions.InputValidationException invalid ? new Dictionary<string, object?> { ["code"] = invalid.Code, ["field"] = invalid.Field } : exception is Application.Features.Events.EventQuotaExceededException ? new Dictionary<string, object?> { ["code"] = "EVENT_QUOTA_EXCEEDED" } : exception is Application.Features.Events.EventPaymentConflictException payment ? new Dictionary<string, object?> { ["code"] = payment.Code } : exception is Domain.Exceptions.VotingStateException { Code: { } votingCode } ? new Dictionary<string, object?> { ["code"] = votingCode } : exception is Domain.Exceptions.SurveyStateException { Code: { } surveyCode } ? new Dictionary<string, object?> { ["code"] = surveyCode } : exception is Domain.Exceptions.EventStateException { Code: { } stateCode } ? new Dictionary<string, object?> { ["code"] = stateCode } : [] } });
    }
}
