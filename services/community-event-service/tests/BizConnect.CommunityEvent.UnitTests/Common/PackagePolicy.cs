using BizConnect.CommunityEvent.Application.Common;
namespace BizConnect.CommunityEvent.UnitTests.Common;
internal sealed class PackagePolicy : ICommunityPackagePolicy
{
    public Exception? Failure { get; set; }
    public string TenantStatus { get; set; } = "ACTIVE";
    public Task<string> TenantStatusAsync(Guid tenant, CancellationToken ct) => Task.FromResult(TenantStatus);
    public List<(Guid Tenant, string Code)> Calls { get; } = [];
    public Task RequireAsync(Guid tenant, string code, CancellationToken ct) { Calls.Add((tenant, code)); return Failure is null ? Task.CompletedTask : Task.FromException(Failure); }
    public Task RequireOperationalAsync(Guid tenant, CancellationToken ct) => Failure is null ? Task.CompletedTask : Task.FromException(Failure);
}
