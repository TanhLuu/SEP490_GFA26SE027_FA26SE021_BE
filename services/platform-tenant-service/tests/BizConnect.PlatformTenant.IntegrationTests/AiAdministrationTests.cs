using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.AiAdministration;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class AiAdministrationTests
{
    private const string Prefix = "/api/admin/platform/ai";
    [PostgreSqlFact]
    public async Task PublicBridge_UsesLiveSuperAdminAuthority_ValidatesTenantAndDtos_AndPreservesSafeErrors()
    {
        using var rsa = RSA.Create(2048);
        var path = Path.GetTempFileName(); await File.WriteAllTextAsync(path, rsa.ExportPkcs8PrivateKeyPem());
        try
        {
            var upstream = new FakeAi(rsa) { ExpectedTime = new(2027, 11, 1, 8, 0, 0, DateTimeKind.Utc) };
            await using var host = new PlatformTenantWebApplicationFactory(true);
            host.Clock.SetUtcNow(new(2027, 11, 1, 8, 0, 0, TimeSpan.Zero));
            var entitlements = new RecordingEntitlementClient();
            host.ConfigureIntegration = builder => builder.ConfigureServices(services =>
            {
                services.AddHttpClient<IAiAdministrationClient, AiAdministrationClient>().ConfigurePrimaryHttpMessageHandler(() => upstream);
                services.AddSingleton<BizConnect.PlatformTenant.Application.Tenants.IAiEntitlementClient>(entitlements);
            });
            host.ConfigureIntegration += builder => builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AiEntitlement:BaseUrl"] = "https://ai.tests/", ["AiEntitlement:AllowedAuthority"] = "ai.tests",
                ["AiServiceAuthentication:Issuer"] = "test-issuer", ["AiServiceAuthentication:Audience"] = "test-ai",
                ["AiServiceAuthentication:KeyId"] = "platform-admin", ["AiServiceAuthentication:PrivateKeyPath"] = path
            }));
            using var anonymous = host.CreateClient(); using var other = host.CreateAuthenticatedClient();
            using var sa = host.CreateAuthenticatedClient(superAdmin: true);
            foreach (var route in new[] { "/providers", "/models", "/statistics", $"/tenants/{Guid.NewGuid()}/token-usage", $"/tenants/{Guid.NewGuid()}/model-policy" })
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Prefix + route)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(Prefix + route)).StatusCode);
            }
            foreach (var route in new[] { "/providers/local", "/models/chat" })
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync(Prefix + route, new { })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await other.PutAsJsonAsync(Prefix + route, new { })).StatusCode);
            }
            var providers = await sa.GetAsync(Prefix + "/providers"); Assert.Equal(HttpStatusCode.OK, providers.StatusCode);
            var text = await providers.Content.ReadAsStringAsync(); Assert.Contains("displayName", text); Assert.DoesNotContain("extraSecret", text);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(Prefix + "/providers/local/available-models")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(Prefix + "/providers/local/available-models")).StatusCode);
            var discovery = await sa.GetAsync(Prefix + "/providers/local/available-models");
            Assert.Equal(HttpStatusCode.OK, discovery.StatusCode);
            var discovered = await discovery.Content.ReadAsStringAsync(); Assert.Contains("qwen", discovered); Assert.DoesNotContain("extraSecret", discovered);
            var adapters = await sa.GetAsync(Prefix + "/adapters"); Assert.Equal(HttpStatusCode.OK, adapters.StatusCode);
            var adapterText = await adapters.Content.ReadAsStringAsync(); Assert.Contains("ANTHROPIC", adapterText); Assert.Contains("requiresApiKey", adapterText); Assert.DoesNotContain("extraSecret", adapterText);
            Assert.Equal(HttpStatusCode.OK, (await sa.PutAsJsonAsync(Prefix + "/providers/local", new AiProviderRequest("Local", "LOCAL", "OPENAI_COMPATIBLE", "http://localhost:11434/v1", null, false, false))).StatusCode);
            var keyed = await sa.PutAsJsonAsync(Prefix + "/providers/local", new AiProviderRequest("Local", "LOCAL", "OPENAI_COMPATIBLE", "http://localhost:11434/v1", "sk-platform-test-secret", false, false));
            Assert.Equal(HttpStatusCode.OK, keyed.StatusCode);
            var keyedText = await keyed.Content.ReadAsStringAsync();
            Assert.DoesNotContain("sk-platform-test-secret", keyedText); Assert.Contains("\"credentialConfigured\":true", keyedText);
            Assert.Equal("sk-platform-test-secret", upstream.LastApiKey);
            Assert.Equal(HttpStatusCode.OK, (await sa.GetAsync(Prefix + "/models")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await sa.PutAsJsonAsync(Prefix + "/models/chat", new AiModelRequest("local", "Chat", "qwen", "CHAT", 4096, 512, true))).StatusCode);
            foreach (var route in new[] { "/providers/local/test", "/models/chat/test" })
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Prefix + route, new { providerCode = "local" })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsJsonAsync(Prefix + route, new { providerCode = "local" })).StatusCode);
                var check = await sa.PostAsJsonAsync(Prefix + route, new { providerCode = "local" });
                Assert.Equal(HttpStatusCode.OK, check.StatusCode);
                var result = await check.Content.ReadAsStringAsync();
                Assert.Contains("AI_CONNECTION_OK", result); Assert.DoesNotContain("extraSecret", result);
            }
            Assert.Equal(HttpStatusCode.OK, (await sa.GetAsync(Prefix + "/statistics")).StatusCode);
            var before = upstream.Calls;
            foreach (var route in new[] { "/providers/local", "/models/chat?providerCode=local" })
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync(Prefix + route)).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await other.DeleteAsync(Prefix + route)).StatusCode);
                var deleted = await sa.DeleteAsync(Prefix + route);
                Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
                Assert.True((await deleted.Content.ReadFromJsonAsync<AiDeletionResponse>())!.Deleted);
            }
            Assert.Equal(HttpStatusCode.BadRequest, (await sa.DeleteAsync(Prefix + "/models/chat")).StatusCode);
            before = upstream.Calls;
            Assert.Equal(HttpStatusCode.NotFound, (await sa.GetAsync(Prefix + $"/tenants/{Guid.NewGuid()}/configuration")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await sa.PutAsJsonAsync(Prefix + "/providers/invalid", new AiProviderRequest("", "FAKE", "openai", "x", "", false, true))).StatusCode);
            Assert.Equal(before, upstream.Calls);
            var setup = await TenantOperationsApiTests.CreateActiveTenantAsync(host, sa, sa, false);
            using (var scope = host.Services.CreateScope())
            {
                var database = scope.ServiceProvider.GetRequiredService<BizConnect.PlatformTenant.Infrastructure.Persistence.PlatformTenantDbContext>();
                var existing = database.PlanVersions.First();
                database.PlanVersions.Add(BizConnect.PlatformTenant.Domain.Entities.PlanVersion.Create(
                    existing.PlanId, 999, 100000, existing.BillingPeriod,
                    host.Clock.GetUtcNow(), null, host.Clock.GetUtcNow(), [], [],
                    [new("local", "chat")]));
                await database.SaveChangesAsync();
            }
            before = upstream.Calls;
            foreach (var route in new[] { "/providers/local", "/models/chat?providerCode=local" })
            {
                var blocked = await sa.DeleteAsync(Prefix + route);
                Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
                Assert.Contains("AI_ADMIN_PACKAGE_REFERENCE", await blocked.Content.ReadAsStringAsync());
            }
            Assert.Equal(before, upstream.Calls);
            upstream.Tenant = setup.TenantId;
            Assert.Equal(HttpStatusCode.OK, (await sa.GetAsync(Prefix + $"/tenants/{setup.TenantId}/model-policy")).StatusCode);
            var target = Prefix + $"/tenants/{setup.TenantId}/configuration";
            Assert.Equal(HttpStatusCode.NotFound, (await sa.GetAsync(target)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await sa.PutAsJsonAsync(target, new { isEnabled = true })).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await sa.GetAsync(Prefix + $"/tenants/{setup.TenantId}/token-usage")).StatusCode);
            upstream.Status = HttpStatusCode.Conflict;
            var conflict = await sa.PutAsJsonAsync(Prefix + "/models/chat", new AiModelRequest("local", "Chat", "changed", "CHAT", null, null, true));
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            Assert.Contains("AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT", await conflict.Content.ReadAsStringAsync());
            upstream.Status = HttpStatusCode.Unauthorized;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await sa.GetAsync(Prefix + "/providers")).StatusCode);
            upstream.Status = HttpStatusCode.OK; upstream.WrongTenant = true;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await sa.GetAsync(Prefix + $"/tenants/{setup.TenantId}/token-usage")).StatusCode);
            // "Sync now": Super Admin only; unknown tenants are rejected before any AI call.
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync(Prefix + "/entitlements/sync", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await other.PostAsync(Prefix + "/entitlements/sync", null)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await sa.PostAsync(Prefix + $"/entitlements/sync?tenantId={Guid.NewGuid()}", null)).StatusCode);
            Assert.Empty(entitlements.Sent);
            before = upstream.Calls; host.RevokeClient(sa);
            Assert.Equal(HttpStatusCode.Unauthorized, (await sa.GetAsync(Prefix + "/providers")).StatusCode); Assert.Equal(before, upstream.Calls);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Transport_RejectsUnsafeDestinationsAndNonJson_WithoutExposingBody()
    {
        var fake = new FakeAi(RSA.Create(2048));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["AiEntitlement:BaseUrl"] = "http://ai.tests/", ["AiEntitlement:AllowedAuthority"] = "ai.tests",
            ["ASPNETCORE_ENVIRONMENT"] = "Production", ["AiEntitlement:AllowLocalHttp"] = "true" }).Build();
        var client = new AiAdministrationClient(new HttpClient(fake), config, TimeProvider.System);
        var failure = await Assert.ThrowsAsync<AiAdministrationFailure>(() => client.SendAsync(AiAdminOperation.Providers, null, null, null, "test", default));
        Assert.Equal(503, failure.Status); Assert.Equal(0, fake.Calls);
        using var rsa = RSA.Create(2048); var path = Path.GetTempFileName(); await File.WriteAllTextAsync(path, rsa.ExportPkcs8PrivateKeyPem());
        try
        {
            config["AiEntitlement:BaseUrl"] = "https://ai.tests/"; config["AiServiceAuthentication:Issuer"] = "test-issuer";
            config["AiServiceAuthentication:Audience"] = "test-ai"; config["AiServiceAuthentication:KeyId"] = "platform-admin";
            config["AiServiceAuthentication:PrivateKeyPath"] = path;
            var handler = new FakeAi(rsa) { Html = true };
            failure = await Assert.ThrowsAsync<AiAdministrationFailure>(() => new AiAdministrationClient(new HttpClient(handler), config, TimeProvider.System)
                .SendAsync(AiAdminOperation.Providers, null, null, null, "test", default));
            Assert.Equal("AI_ADMIN_INVALID_RESPONSE", failure.Code); Assert.DoesNotContain("sensitive", failure.Message);
        }
        finally { File.Delete(path); }
    }

    internal sealed class RecordingEntitlementClient : BizConnect.PlatformTenant.Application.Tenants.IAiEntitlementClient
    {
        public readonly System.Collections.Concurrent.ConcurrentQueue<BizConnect.PlatformTenant.Application.Tenants.AiEntitlementSnapshot> Sent = new();
        public Task SendAsync(BizConnect.PlatformTenant.Application.Tenants.AiEntitlementSnapshot snapshot, CancellationToken ct)
        {
            Sent.Enqueue(snapshot);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAi(RSA rsa) : HttpMessageHandler
    {
        public int Calls; public Guid Tenant; public bool WrongTenant; public bool Html; public string? LastApiKey;
        public DateTime? ExpectedTime;
        public HttpStatusCode Status = HttpStatusCode.OK;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            var token = request.Headers.Authorization!.Parameter!;
            var validated = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters {
                ValidIssuer = "test-issuer", ValidAudience = "test-ai", IssuerSigningKey = new RsaSecurityKey(rsa),
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ValidateLifetime = false });
            Assert.True(validated.IsValid); var jwt = new JsonWebToken(token);
            Assert.Equal("platform-tenant-service", jwt.Subject); Assert.Equal("platform-admin", jwt.Kid);
            // The test host uses a deterministic business clock; validate its explicit JWT window.
            Assert.Equal(TimeSpan.FromSeconds(120), jwt.ValidTo - jwt.ValidFrom);
            if (ExpectedTime is not null) Assert.Equal(ExpectedTime.Value, jwt.ValidFrom);
            Assert.Single(request.Headers.GetValues("X-Correlation-Id"));
            if (request.Content is not null)
            {
                var body = await request.Content.ReadAsStringAsync(ct); if (request.Method == HttpMethod.Put) Assert.Contains("is_enabled", body);
                if (request.Method == HttpMethod.Put && request.RequestUri!.AbsolutePath.Contains("/providers/"))
                {
                    Assert.DoesNotContain("apiKey", body); Assert.Contains("clear_api_key", body);
                    using var sent = System.Text.Json.JsonDocument.Parse(body);
                    LastApiKey = sent.RootElement.GetProperty("api_key").ValueKind == System.Text.Json.JsonValueKind.String ? sent.RootElement.GetProperty("api_key").GetString() : null;
                }
                if (request.RequestUri!.AbsolutePath.EndsWith("/models/chat/test")) Assert.Contains("provider_code", body);
                Assert.DoesNotContain("isEnabled", body); Assert.DoesNotContain("Authorization", body);
            }
            if (Html) return new(HttpStatusCode.OK) { Content = new StringContent("<html>sensitive upstream</html>", Encoding.UTF8, "text/html") };
            if (Status != HttpStatusCode.OK) return new(Status) { Content = JsonContent.Create(new { code = "AI_ADMIN_HISTORICAL_IDENTITY_CONFLICT", extraSecret = "sensitive" }) };
            if (request.Method == HttpMethod.Delete)
            {
                Assert.NotNull(request.Content);
                Assert.Equal("application/json", request.Content.Headers.ContentType!.MediaType);
                Assert.Equal("{}", await request.Content.ReadAsStringAsync(ct));
                if (request.RequestUri!.AbsolutePath.Contains("/models/")) Assert.Equal("?provider_code=local", request.RequestUri.Query);
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { deleted = true, extraSecret = "sensitive" }) };
            }
            var at = DateTimeOffset.UtcNow;
            object provider = new { id = Guid.NewGuid(), code = "local", display_name = "Local", provider_kind = "LOCAL", adapter_type = "OPENAI_COMPATIBLE", base_url = "http://localhost:11434/v1", credential_configured = LastApiKey is not null, credential_updated_at = (DateTimeOffset?)null, is_enabled = true, created_at = at, updated_at = at, extraSecret = "sensitive" };
            object model = new { id = Guid.NewGuid(), provider_id = Guid.NewGuid(), code = "chat", display_name = "Chat", provider_model_name = "qwen", model_kind = "CHAT", is_enabled = true, created_at = at, updated_at = at };
            var tenant = WrongTenant ? Guid.NewGuid() : Tenant;
            var period = new { period_start = at, period_end = at.AddDays(1), budget = (long?)10000, used_tokens = 20L, reserved_tokens = 0L, remaining_tokens = 9980L, unlimited = false, reset_at = at.AddDays(1) };
            object output = request.RequestUri!.AbsolutePath switch {
                var p when p.EndsWith("/available-models") => new { success = true, code = "AI_CONNECTION_OK", provider_code = "local", models = new[] { "qwen", "embed" }, extraSecret = "sensitive" },
                var p when p.EndsWith("/test") => new { success = true, code = "AI_CONNECTION_OK", provider_code = "local", model_code = p.Contains("/models/") ? "chat" : null, model_available = (bool?)true, checked_at = at, extraSecret = "sensitive" },
                "/internal/ai/admin/statistics" => new { models = Array.Empty<object>(), accounted_tokens_all_time = 0, extraSecret = "sensitive" },
                "/internal/ai/admin/providers" => new[] { provider }, "/internal/ai/admin/models" => new[] { model },
                "/internal/ai/admin/adapters" => new object[] {
                    new { code = "OPENAI_COMPATIBLE", display_name = "Tương thích OpenAI", default_base_url = (string?)null, requires_api_key = false, supports_structured_output = true, supports_model_list = true, extraSecret = "sensitive" },
                    new { code = "ANTHROPIC", display_name = "Anthropic", default_base_url = "https://api.anthropic.com", requires_api_key = true, supports_structured_output = true, supports_model_list = true } },
                var p when p.Contains("/providers/") => provider, var p when p.Contains("/models/") => model,
                var p when p.EndsWith("model-policy") => new { tenant_id = tenant, ai_models = new[] { new { provider_code = "local", model_code = "chat" } }, source_plan_version_id = Guid.NewGuid(), effective_until = at.AddMinutes(2) },
                var p when p.EndsWith("token-usage") => new { tenant_id = tenant, daily = period, monthly = period },
                _ => new { tenant_id = tenant, default_provider_code = "local", default_model_code = "chat", is_enabled = true, created_at = at, updated_at = at }
            };
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(output) };
        }
    }
}
