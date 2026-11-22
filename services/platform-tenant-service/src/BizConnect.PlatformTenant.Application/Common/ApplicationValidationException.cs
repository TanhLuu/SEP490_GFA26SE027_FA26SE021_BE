namespace BizConnect.PlatformTenant.Application.Common;
public sealed class ApplicationValidationException(string message, string? code = null) : Exception(message)
{
    public string? Code { get; } = code;
}
