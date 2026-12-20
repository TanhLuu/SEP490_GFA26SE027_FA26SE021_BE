using BizConnect.Http;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Rules;
using Microsoft.AspNetCore.Diagnostics;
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
            _ => (StatusCodes.Status500InternalServerError, ProblemResponses.UnexpectedTitle)};
        if (status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled PlatformTenant API exception.");

        var detail = status == StatusCodes.Status500InternalServerError ? "The server could not complete the request."
            : exception is DbUpdateException ? "The operation conflicts with current data. Reload and retry."
            : exception.Message;
        var code = exception switch
        {
            BizConnect.PlatformTenant.Application.Features.AiAdministration.AiAdministrationFailure aiFailure => aiFailure.Code,
            ApplicationValidationException { Code: { } validationCode } => validationCode,
            ConflictException { Code: { } conflictCode } => conflictCode,
            BizConnect.Storage.PrivateFileException fileError => fileError.Code,
            DomainValidationException { Field: not null } => "PROFILE_FIELD_INVALID",
            _ => null
        };
        var problem = ProblemResponses.Problem(status, title, detail, httpContext.Request.Path, code);
        if (exception is DomainValidationException { Field: { } field })
            problem.Extensions["field"] = field;

        return await ProblemResponses.TryWriteAsync(problemDetailsService, httpContext, problem, exception);
    }
}
