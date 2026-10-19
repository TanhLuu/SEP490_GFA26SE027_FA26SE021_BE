namespace BizConnect.PlatformTenant.Domain.Exceptions;

public sealed class DomainValidationException : Exception
{
    public string? Field { get; init; }
    public DomainValidationException(string message)
        : base(message)
    {
    }

    public DomainValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
