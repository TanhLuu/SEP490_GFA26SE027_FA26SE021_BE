namespace BizConnect.CommunityEvent.Application.Common;
/// <param name="Interruptions">Every time the association stopped operating, whatever its status is now.</param>
/// <param name="LastClosedAt">The newest time it was closed, also after a reopening; null when never.</param>
public sealed record TenantStanding(string Status, IReadOnlyList<TenantInterruption> Interruptions, DateTimeOffset? LastClosedAt = null)
{
    public bool IsActive => Status == "ACTIVE";
}
/// <summary>From the moment the association stopped operating until it operated again; <paramref name="To"/> is null while it lasts.</summary>
public sealed record TenantInterruption(DateTimeOffset From, DateTimeOffset? To)
{
    public bool Covers(DateTimeOffset at) => From <= at && (To is null || To > at);
}

/// <summary>Package capability and operating state of the association's platform subscription.</summary>
public interface ICommunityPackagePolicy
{
    Task RequireAsync(Guid tenant, string code, CancellationToken ct);
    Task RequireOperationalAsync(Guid tenant, CancellationToken ct);
    Task<string> TenantStatusAsync(Guid tenant, CancellationToken ct);
    /// <summary>The same status with the past interruptions, for work decided by when something happened rather than by the status now.</summary>
    async Task<TenantStanding> StandingAsync(Guid tenant, CancellationToken ct) => new(await TenantStatusAsync(tenant, ct), []);
}

public sealed class UnavailablePackagePolicy : ICommunityPackagePolicy
{
    public Task<string> TenantStatusAsync(Guid tenant, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
    public Task RequireAsync(Guid tenant, string code, CancellationToken ct) => throw new ExternalDependencyUnavailableException();
}
