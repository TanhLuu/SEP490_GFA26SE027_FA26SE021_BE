using System.Reflection;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AiAdministration;
using BizConnect.PlatformTenant.Application.Common;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class AiCacheBoundaryTests
{
    private sealed class Account(string role) : ICurrentAccount
    {
        public bool IsAuthenticated => true;
        public Guid? AccountId { get; } = Guid.NewGuid();
        public Guid? TenantId => null;
        public IReadOnlyCollection<string> Roles => [role];
        public IReadOnlyCollection<string> Permissions => [];
        public bool IsSuperAdmin => role == "SUPER_ADMIN";
        public bool HasPermission(string permission) => false;
    }
    public class UnusedRepository : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) => throw new InvalidOperationException("Repository was unexpectedly called.");
    }
    private sealed class Guard : IAiAdministrationDeletionGuard
    {
        public Task<bool> IsReferencedAsync(string provider, string? model, CancellationToken ct) => Task.FromResult(false);
    }
    private sealed class Client : IAiAdministrationClient
    {
        public object? Body;
        public int Calls;
        public Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
        { Calls++; Body = body; return Task.FromResult<object>(new AiCacheResetResponse(true, tenant, ((AiCacheResetCommand)body!).RequestId)); }
    }
    [Theory]
    [InlineData("ASSOCIATION_ADMIN")]
    [InlineData("BUSINESS_OWNER")]
    public async Task Other_roles_cannot_reset_or_read_cache(string role)
    {
        var client = new Client();
        var service = new AiAdministrationService(new Account(role), DispatchProxy.Create<ITenantRepository, UnusedRepository>(), client, new Guard());
        foreach (var operation in new[] { AiAdminOperation.ResetCache, AiAdminOperation.CacheStatus })
            await Assert.ThrowsAsync<ForbiddenException>(() => service.ExecuteAsync(operation, null, null, new AiCacheResetRequest(Guid.NewGuid()), "test", default));
        Assert.Equal(0, client.Calls);
    }
    [Fact]
    public async Task SA_identity_is_injected_by_backend_and_empty_request_is_rejected()
    {
        var account = new Account("SUPER_ADMIN"); var client = new Client();
        var service = new AiAdministrationService(account, DispatchProxy.Create<ITenantRepository, UnusedRepository>(), client, new Guard());
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.ExecuteAsync(AiAdminOperation.ResetCache, null, null, new AiCacheResetRequest(Guid.Empty), "test", default));
        var identity = Guid.NewGuid();
        await service.ExecuteAsync(AiAdminOperation.ResetCache, null, null, new AiCacheResetRequest(identity), "test", default);
        var command = Assert.IsType<AiCacheResetCommand>(client.Body);
        Assert.Equal(account.AccountId, command.ActorAccountId); Assert.Equal(identity, command.RequestId); Assert.Null(command.TenantId);
    }
}
