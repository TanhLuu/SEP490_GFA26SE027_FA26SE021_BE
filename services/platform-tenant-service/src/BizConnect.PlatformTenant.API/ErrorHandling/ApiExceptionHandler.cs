using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.API.ErrorHandling;
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetailsService, ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var(status, title) = exception switch
        {
            BizConnect.PlatformTenant.Application.Features.AiAdministration.AiAdministrationFailure failure => (failure.Status, "AI administration request failed"),
            BizConnect.Storage.PrivateFileException file => (file.Status, "Private file unavailable"),
            DomainValidationException => (StatusCodes.Status400BadRequest, "Validation failed"),
            ApplicationValidationException => (StatusCodes.Status400BadRequest, "Validation failed"),
            ForbiddenException => (StatusCodes.Status403Forbidden, "Access denied"),
            NotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            ConflictException => (StatusCodes.Status409Conflict, "Resource conflict"),
            DbUpdateException => (StatusCodes.Status409Conflict, "Resource conflict"),
            ServiceUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Service unavailable"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")};
        if (status == StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Unhandled PlatformTenant API exception.");
        }

        httpContext.Response.StatusCode = status;
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = status == StatusCodes.Status500InternalServerError ? "The server could not complete the request." : exception is DbUpdateException ? "The operation conflicts with current data. Reload and retry." : exception.Message,
            Instance = httpContext.Request.Path
        };
        if (exception is BizConnect.PlatformTenant.Application.Features.AiAdministration.AiAdministrationFailure aiFailure)
            problem.Extensions["code"] = aiFailure.Code;
        if (exception is ApplicationValidationException { Code: { } code })
            problem.Extensions["code"] = code;
        if (exception is ConflictException { Code: { } conflictCode })
            problem.Extensions["code"] = conflictCode;
        if (exception is BizConnect.Storage.PrivateFileException fileError)
            problem.Extensions["code"] = fileError.Code;
        if (exception is DomainValidationException { Field: { } field })
        {
            problem.Extensions["code"] = "PROFILE_FIELD_INVALID";
            problem.Extensions["field"] = field;
        }

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext { HttpContext = httpContext, Exception = exception, ProblemDetails = problem });
    }
}
