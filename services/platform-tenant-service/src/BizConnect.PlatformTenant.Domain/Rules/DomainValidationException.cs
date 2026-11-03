namespace BizConnect.PlatformTenant.Domain.Rules;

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
