namespace BizConnect.PlatformTenant.Application.Common;

public sealed class ApplicationValidationException(string message, string? code = null) : Exception(message)
{
    public string? Code { get; } = code;
}

public sealed class NotFoundException(string message) : Exception(message);

public sealed class ForbiddenException(string message) : Exception(message);

public sealed class ServiceUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public sealed class ConflictException : Exception
{
    public ConflictException(string message)
        : base(message)
    {
    }

    /// <summary>A conflict with a stable code the client can explain (returned as ProblemDetails <c>code</c>).</summary>
    public ConflictException(string message, string code)
        : base(message)
    {
        Code = code;
    }

    public string? Code { get; }

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
