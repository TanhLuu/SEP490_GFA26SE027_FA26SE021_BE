using System.Reflection;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.API.Controllers;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AiAdministration;
using BizConnect.PlatformTenant.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class AiTokenResetBoundaryTests
{
    [Theory]
    [InlineData(false, "SUPER_ADMIN")]
    [InlineData(true, "ASSOCIATION_ADMIN")]
    [InlineData(true, "BUSINESS_OWNER")]
    public async Task UsagePolicyIsSaOnlyForBothReadAndWrite(bool authenticated, string role)
    {
        var client = new Client();
        var service = new AiAdministrationService(new Account(authenticated, role), DispatchProxy.Create<ITenantRepository, UnusedRepository>(), client, new Guard());
        foreach (var operation in new[] { AiAdminOperation.UsagePolicy, AiAdminOperation.PutUsagePolicy })
            await Assert.ThrowsAsync<ForbiddenException>(() => service.ExecuteAsync(operation, null, null, null, "policy", default));
        Assert.Null(client.Body);
    }
    [Fact]
    public async Task UsagePolicyValidatesNestedLimitsAndTakesActorFromSession()
    {
        var account = new Account(true, "SUPER_ADMIN"); var client = new Client();
        var service = new AiAdministrationService(account, DispatchProxy.Create<ITenantRepository, UnusedRepository>(), client, new Guard());
        var configuration = new AiUsageConfiguration("STANDARD", 768, 1280, 512, 768, 6000, 3000, true, 600, 1);
        foreach (var invalid in new[] { configuration with { MaxFailovers = 3 }, configuration with { CacheSeconds = 0 }, configuration with { CacheSeconds = 2592001 }, configuration with { SummaryOutputTokens = 128 } })
            await Assert.ThrowsAsync<ApplicationValidationException>(() => service.ExecuteAsync(AiAdminOperation.PutUsagePolicy, null, null,
                new AiUsagePolicyRequest(Guid.NewGuid(), 0, invalid, null), "policy", default));
        var id = Guid.NewGuid();
        await service.ExecuteAsync(AiAdminOperation.PutUsagePolicy, null, null, new AiUsagePolicyRequest(id, 0, configuration, null), "policy", default);
        var sent = Assert.IsType<AiUsagePolicyCommand>(client.Body);
        Assert.Equal(account.AccountId, sent.ActorAccountId); Assert.Equal(id, sent.RequestId);
        Assert.Equal(configuration, sent.Configuration);
        foreach (var seconds in new[] { 86400, 604800, 2592000 })
        {
            var daily = configuration with { CacheSeconds = seconds };
            await service.ExecuteAsync(AiAdminOperation.PutUsagePolicy, null, null, new AiUsagePolicyRequest(Guid.NewGuid(), 0, daily, null), "policy", default);
            Assert.Equal(daily, Assert.IsType<AiUsagePolicyCommand>(client.Body).Configuration);
        }
        await Assert.ThrowsAsync<ApplicationValidationException>(() => service.ExecuteAsync(AiAdminOperation.PutUsagePolicy, null, null,
            new AiUsagePolicyRequest(Guid.NewGuid(), 0, configuration, 1), "policy", default));
    }
    private sealed class Account(bool authenticated, string role) : ICurrentAccount
    {
        public bool IsAuthenticated => authenticated;
        public Guid? AccountId { get; } = Guid.NewGuid();
        public Guid? TenantId => null;
        public IReadOnlyCollection<string> Roles => [role];
        public IReadOnlyCollection<string> Permissions => [];
        public bool IsSuperAdmin => role == "SUPER_ADMIN";
        public bool HasPermission(string permission) => false;
    }
    public class UnusedRepository : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new InvalidOperationException("Repository was unexpectedly called.");
    }
    private sealed class Guard : IAiAdministrationDeletionGuard
    {
        public Task<bool> IsReferencedAsync(string provider, string? model, CancellationToken ct) => Task.FromResult(false);
    }
    private sealed class Client : IAiAdministrationClient
    {
        public object? Body;
        public Task<object> SendAsync(AiAdminOperation operation, string? code, Guid? tenant, object? body, string correlation, CancellationToken ct)
        { Body = body; return Task.FromResult(new object()); }
    }
    [Theory]
    [InlineData(false, "SUPER_ADMIN")]
    [InlineData(true, "ASSOCIATION_ADMIN")]
    [InlineData(true, "BUSINESS_OWNER")]
    public async Task NonSuperAdminsCannotReset(bool authenticated, string role)
    {
        var client = new Client();
        var service = new AiAdministrationService(new Account(authenticated, role), DispatchProxy.Create<ITenantRepository, UnusedRepository>(), client, new Guard());
        await Assert.ThrowsAsync<ForbiddenException>(() => service.ExecuteAsync(AiAdminOperation.ResetTokens, null, null,
            new AiTokenResetRequest("DAILY", Guid.NewGuid()), "test", default));
        Assert.Null(client.Body);
    }
    [Fact]
    public async Task ResetUsesAuthoritativeSaAccountAndValidatesTheOperation()
    {
        var account = new Account(true, "SUPER_ADMIN"); var client = new Client();
        var service = new AiAdministrationService(account, DispatchProxy.Create<ITenantRepository, UnusedRepository>(), client, new Guard());
        foreach (var request in new[] { new AiTokenResetRequest("YEARLY", Guid.NewGuid()), new AiTokenResetRequest("DAILY", Guid.Empty) })
            await Assert.ThrowsAsync<ApplicationValidationException>(() => service.ExecuteAsync(AiAdminOperation.ResetTokens, null, null, request, "test", default));
        Assert.Null(client.Body);
        var id = Guid.NewGuid();
        await service.ExecuteAsync(AiAdminOperation.ResetTokens, null, null, new AiTokenResetRequest("BOTH", id), "test", default);
        var sent = Assert.IsType<AiTokenResetCommandBody>(client.Body);
        Assert.Equal(account.AccountId, sent.ActorAccountId); Assert.Equal(id, sent.RequestId); Assert.Null(sent.TenantId);
    }
    [Fact]
    public void PublicControllerRequiresSuperAdminPolicy()
    {
        var policy = typeof(AdminAiController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.Equal(AuthorizationPolicies.SuperAdminOnly, policy?.Policy);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task SignedClientUsesExactResetContractAndRejectsForeignTenantResponse(bool single, bool foreignResponse)
    {
        using var rsa = RSA.Create(2048);
        using var key = new TemporaryKey(rsa);
        Guid? tenant = single ? Guid.NewGuid() : null;
        var actor = Guid.NewGuid(); var requestId = Guid.NewGuid();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["ASPNETCORE_ENVIRONMENT"] = "Development", ["AiEntitlement:AllowLocalHttp"] = "true",
            ["AiEntitlement:BaseUrl"] = "http://localhost:5901/", ["AiEntitlement:AllowedAuthority"] = "localhost:5901",
            ["AiServiceAuthentication:PrivateKeyPath"] = key.FilePath, ["AiServiceAuthentication:KeyId"] = "reset-key",
            ["AiServiceAuthentication:Issuer"] = "https://machine.test", ["AiServiceAuthentication:Audience"] = "ai-service"
        }).Build();
        using var http = new HttpClient(new Wire(actor, requestId, tenant, foreignResponse));
        var client = new AiAdministrationClient(http, config, TimeProvider.System);
        var call = () => client.SendAsync(AiAdminOperation.ResetTokens, null, tenant,
            new AiTokenResetCommandBody("DAILY", requestId, actor, tenant), "reset-contract", default);
        if (foreignResponse)
            Assert.Equal("AI_ADMIN_INVALID_RESPONSE", (await Assert.ThrowsAsync<AiAdministrationFailure>(call)).Code);
        else
        {
            var result = Assert.IsType<AiTokenResetResponse>(await call());
            Assert.Equal(requestId, result.RequestId); Assert.Equal(tenant, result.TenantId);
        }
    }
    private sealed class TemporaryKey : IDisposable
    {
        public string FilePath { get; } = Path.GetTempFileName();
        public TemporaryKey(RSA rsa) => File.WriteAllText(FilePath, rsa.ExportPkcs8PrivateKeyPem());
        public void Dispose() => File.Delete(FilePath);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignedUsagePolicyUsesExactPathMethodAndActor(bool writing)
    {
        using var rsa = RSA.Create(2048); using var key = new TemporaryKey(rsa);
        var actor = Guid.NewGuid(); var id = Guid.NewGuid();
        var configuration = new AiUsageConfiguration("STANDARD", 768, 1280, 512, 768, 6000, 3000, true, 600, 1);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["ASPNETCORE_ENVIRONMENT"] = "Development", ["AiEntitlement:AllowLocalHttp"] = "true",
            ["AiEntitlement:BaseUrl"] = "http://localhost:5901/", ["AiEntitlement:AllowedAuthority"] = "localhost:5901",
            ["AiServiceAuthentication:PrivateKeyPath"] = key.FilePath, ["AiServiceAuthentication:KeyId"] = "policy-key",
            ["AiServiceAuthentication:Issuer"] = "https://machine.test", ["AiServiceAuthentication:Audience"] = "ai-service"
        }).Build();
        using var http = new HttpClient(new PolicyWire(writing, actor, id, configuration));
        var client = new AiAdministrationClient(http, config, TimeProvider.System);
        var result = Assert.IsType<AiUsagePolicyResponse>(await client.SendAsync(
            writing ? AiAdminOperation.PutUsagePolicy : AiAdminOperation.UsagePolicy, null, null,
            writing ? new AiUsagePolicyCommand(id, actor, 0, configuration, null) : null, "policy-contract", default));
        Assert.Equal(1, result.Current.Version); Assert.Equal(configuration, result.Current.Configuration);
    }
    private sealed class PolicyWire(bool writing, Guid actor, Guid id, AiUsageConfiguration configuration) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(writing ? HttpMethod.Put : HttpMethod.Get, request.Method);
            Assert.Equal("/internal/ai/admin/usage-policy", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            if (writing)
            {
                using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
                Assert.Equal(actor, body.RootElement.GetProperty("actor_account_id").GetGuid());
                Assert.Equal(id, body.RootElement.GetProperty("request_id").GetGuid());
                Assert.Equal(768, body.RootElement.GetProperty("configuration").GetProperty("chat_output_tokens").GetInt32());
                Assert.Equal(0, body.RootElement.GetProperty("expected_version").GetInt32());
            }
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new AiUsagePolicyResponse(
                new(1, configuration, actor, DateTimeOffset.UtcNow, null)), options: new JsonSerializerOptions(JsonSerializerDefaults.Web)
                    { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower }) };
        }
    }
    private sealed class Wire(Guid actor, Guid requestId, Guid? tenant, bool foreign) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/internal/ai/admin/token-usage/reset", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal(actor, body.RootElement.GetProperty("actor_account_id").GetGuid());
            Assert.Equal(requestId, body.RootElement.GetProperty("request_id").GetGuid());
            Assert.Equal("DAILY", body.RootElement.GetProperty("period_kind").GetString());
            var actual = body.RootElement.GetProperty("tenant_id");
            Assert.Equal(tenant, actual.ValueKind == JsonValueKind.Null ? (Guid?)null : actual.GetGuid());
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new {
                request_id = requestId, tenant_id = foreign ? Guid.NewGuid() : tenant, period_kind = "DAILY",
                affected_tenants = 1, cleared_tokens = 21, reset_at = DateTimeOffset.UtcNow, duplicate = false }) };
        }
    }
}
