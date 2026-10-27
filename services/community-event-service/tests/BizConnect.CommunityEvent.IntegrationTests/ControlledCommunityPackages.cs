using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;

namespace BizConnect.CommunityEvent.IntegrationTests;

internal sealed class ControlledCommunityPackages : ICommunityPackagePolicy
{
    public HashSet<string> Disabled { get; } = [];
    public bool Unavailable { get; set; }
    public List<(Guid Tenant, string Code)> Calls { get; } = [];
    public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => Unavailable ? throw new ExternalDependencyUnavailableException() : Task.CompletedTask;
    public Task RequireAsync(Guid tenant, string code, CancellationToken ct)
    {
        Calls.Add((tenant, code));
        if (Unavailable) throw new ExternalDependencyUnavailableException();
        if (Disabled.Contains(code)) throw new ForbiddenException();
        return Task.CompletedTask;
    }
}
