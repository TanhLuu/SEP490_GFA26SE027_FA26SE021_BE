using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using BizConnect.PlatformTenant.Infrastructure.External;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Infrastructure;

public sealed class PlatformMachineClientTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "platform-machine-" + Guid.NewGuid().ToString("N"));
    private readonly RSA _key = RSA.Create(2048);

    public PlatformMachineClientTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        _key.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task TokensAreSignedWithTheConfiguredKeyAndBoundToTheTenant()
    {
        var client = Client(PrivateKeyFile());
        var tenant = Guid.NewGuid();

        var first = Validate(await client.CreateTokenAsync("Notification", tenant, "notification.in-app.deliver", default));
        var second = Validate(await client.CreateTokenAsync("Notification", tenant, "notification.in-app.deliver", default));

        Assert.Equal(tenant.ToString(), first.Claims.Single(c => c.Type == "tenant_id").Value);
        Assert.Equal("notification-service", first.Audiences.Single());
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public async Task PlatformTokensCarryNoTenant()
    {
        var token = Validate(await Client(PrivateKeyFile()).CreatePlatformTokenAsync("Notification", "notification.in-app.deliver", default));

        Assert.DoesNotContain(token.Claims, c => c.Type == "tenant_id");
        Assert.Equal("notification.in-app.deliver", token.Claims.Single(c => c.Type == "scope").Value);
    }

    [Fact]
    public async Task TenantTokensRequireATenant() =>
        await Assert.ThrowsAsync<InvalidOperationException>(() => Client(PrivateKeyFile()).CreateTokenAsync("Iam", Guid.Empty, "iam.tenant-access.manage", default));

    [Fact]
    public async Task APublicKeyIsNotASigningKey()
    {
        var path = Path.Combine(_folder, "public.pem");
        await File.WriteAllTextAsync(path, _key.ExportSubjectPublicKeyInfoPem());

        await Assert.ThrowsAsync<InvalidOperationException>(() => Client(path).CreateTokenAsync("Iam", Guid.NewGuid(), "iam.tenant-access.manage", default));
    }

    [Fact]
    public async Task StorageStatusAsksEveryServiceTogetherAndKeepsTheirOrder()
    {
        // Every answer waits until all four services were asked: asked one after another, each would time out instead.
        var handler = new GatedHandler(ServiceTenantStorage.Services.Length);
        var storage = new ServiceTenantStorage(Client(PrivateKeyFile(), handler));

        var states = await storage.StatusAsync(Guid.NewGuid(), default);

        Assert.Equal(ServiceTenantStorage.Services.Select(s => s.Name), states.Select(s => s.Service));
        Assert.All(states, state => Assert.Equal("READY", state.Status));
    }

    private string PrivateKeyFile()
    {
        var path = Path.Combine(_folder, "private.pem");
        if (!File.Exists(path))
            File.WriteAllText(path, _key.ExportPkcs8PrivateKeyPem());
        return path;
    }

    private static PlatformMachineClient Client(string keyPath, HttpMessageHandler? handler = null) =>
        new(new HttpClient(handler ?? new GatedHandler(1)) { Timeout = TimeSpan.FromSeconds(10) }, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PlatformServiceCredentials:Issuer"] = "unit-platform",
            ["PlatformServiceCredentials:KeyId"] = "unit-kid",
            ["PlatformServiceCredentials:PrivateKeyPath"] = keyPath,
            ["PlatformIntegration:CommunityBaseUrl"] = "https://community.test/",
            ["PlatformIntegration:CompanyBaseUrl"] = "https://company.test/",
            ["PlatformIntegration:AiBaseUrl"] = "https://ai.test/",
            ["PlatformIntegration:NotificationBaseUrl"] = "https://notification.test/"
        }).Build());

    private JwtSecurityToken Validate(string token)
    {
        new JwtSecurityTokenHandler().ValidateToken(token, new TokenValidationParameters
        {
            ValidIssuer = "unit-platform", ValidateAudience = false, IssuerSigningKey = new RsaSecurityKey(_key.ExportParameters(false)) { KeyId = "unit-kid" }
        }, out var validated);
        return (JwtSecurityToken)validated;
    }

    private sealed class GatedHandler(int expected) : HttpMessageHandler
    {
        private readonly TaskCompletionSource _all = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _arrived;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (Interlocked.Increment(ref _arrived) >= expected)
                _all.TrySetResult();
            await _all.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            return new(HttpStatusCode.OK) { Content = new StringContent("{\"status\":\"READY\"}", Encoding.UTF8, "application/json") };
        }
    }
}
