namespace BizConnect.PlatformTenant.Application.Abstractions.Security;

/// <summary>The Authorization header of the request being served, forwarded to services that act on the caller's behalf.</summary>
public interface ICallerAuthorization
{
    string? Header { get; }
}
