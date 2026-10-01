namespace BizConnect.PlatformTenant.Application.Common;

public sealed class ApplicationValidationException(string message) : Exception(message);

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

    public ConflictException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
