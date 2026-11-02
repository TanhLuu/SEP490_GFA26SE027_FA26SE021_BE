namespace BizConnect.CommunityEvent.Application.Common;
/// <summary>Package capability and operating state of the association's platform subscription.</summary>
public interface ICommunityPackagePolicy
{
    Task RequireAsync(Guid tenant, string code, CancellationToken ct);
    Task RequireOperationalAsync(Guid tenant, CancellationToken ct);
}

public sealed class UnavailablePackagePolicy : ICommunityPackagePolicy
{
    public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task RequireAsync(Guid tenant, string code, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
}
