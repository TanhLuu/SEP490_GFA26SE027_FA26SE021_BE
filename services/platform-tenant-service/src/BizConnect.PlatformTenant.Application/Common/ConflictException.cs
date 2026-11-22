namespace BizConnect.PlatformTenant.Application.Common;
public sealed class ConflictException : Exception
{
    public ConflictException(string message) : base(message)
    {
    }

    /// <summary>A conflict with a stable code the client can explain (returned as ProblemDetails <c>code</c>).</summary>
    public ConflictException(string message, string code) : base(message)
    {
        Code = code;
    }

    public string? Code { get; }

    public ConflictException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
