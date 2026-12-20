using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.Http;

/// <summary>Shared mechanics for API error responses written as RFC 7807 problem details through the host's
/// <see cref="IProblemDetailsService"/> (content type application/problem+json, the <c>type</c> link, status, title,
/// extensions and any CustomizeProblemDetails callback are produced exactly as before). Each service keeps its own
/// exception mapping, titles, codes and extra members.</summary>
public static class ProblemResponses
{
    /// <summary>The public title used for unexpected failures when a service does not pick its own.</summary>
    public const string UnexpectedTitle = "An unexpected error occurred";

    /// <summary>Creates a problem details with status, title and optional detail/instance. The optional code and traceId
    /// extensions are appended, in that order, when given; further extensions (field, limits, ...) are added by the
    /// caller afterwards in the order the response must show them.</summary>
    public static ProblemDetails Problem(int status, string title, string? detail = null, string? instance = null,
        string? code = null, string? traceId = null)
    {
        var problem = new ProblemDetails { Status = status, Title = title, Detail = detail, Instance = instance };
        if (code is not null)
            problem.Extensions["code"] = code;
        if (traceId is not null)
            problem.Extensions["traceId"] = traceId;
        return problem;
    }

    /// <summary>Writes the problem details through the host's problem details service (TryWriteAsync), after setting the
    /// response status code, and reports whether it was written.</summary>
    public static ValueTask<bool> TryWriteAsync(IProblemDetailsService problems, HttpContext context, ProblemDetails problem, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(problems);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(problem);
        context.Response.StatusCode = problem.Status ?? context.Response.StatusCode;
        return problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem, Exception = exception });
    }

    /// <summary>Writes the problem details through the host's problem details service (WriteAsync, which fails the
    /// request when nothing could be written), after setting the response status code.</summary>
    public static ValueTask WriteAsync(IProblemDetailsService problems, HttpContext context, ProblemDetails problem, Exception? exception = null)
    {
        ArgumentNullException.ThrowIfNull(problems);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(problem);
        context.Response.StatusCode = problem.Status ?? context.Response.StatusCode;
        return problems.WriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem, Exception = exception });
    }
}
