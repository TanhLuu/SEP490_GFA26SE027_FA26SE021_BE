using System.Net;
using System.Net.Http.Json;
using BizConnect.Notification.Infrastructure.Persistence.Seeding;
using BizConnect.Notification.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.Notification.IntegrationTests.Features.InAppNotifications;

/// <summary>Platform &amp; Tenant's in-app notices: a platform-signed machine token with its own scope, bound to the
/// association the notice is for (or to none, for a notice to platform administrators).</summary>
[Collection(TestCollection.Name)]
public sealed class PlatformDeliveryTests : IAsyncLifetime
{
    private const string Path = "/api/internal/notifications/in-app";
    private readonly PostgreSqlFixture fixture;
    private IntegrationWebApplicationFactory factory = null!;
    private HttpClient client = null!;

    public PlatformDeliveryTests(PostgreSqlFixture fixture) => this.fixture = fixture;

    public async Task InitializeAsync()
    {
        await fixture.ResetAsync();
        factory = new(fixture);
        client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<NotificationSeedService>().SeedAsync();
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task APlatformNoticeWithoutAnAssociationIsDelivered()
    {
        using var response = await SendAsync(Token("notification.in-app.deliver", null), Notice(null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ANoticeMustAddressTheAssociationItsTokenIsBoundTo()
    {
        using var unbound = await SendAsync(Token("notification.in-app.deliver", null), Notice(Guid.NewGuid()));
        using var foreign = await SendAsync(Token("notification.in-app.deliver", Guid.NewGuid()), Notice(Guid.NewGuid()));
        using var widened = await SendAsync(Token("notification.in-app.deliver", Guid.NewGuid()), Notice(null));

        Assert.Equal(HttpStatusCode.Forbidden, unbound.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, widened.StatusCode);
    }

    [Fact]
    public async Task OtherScopesAndTheRetiredSharedCredentialAreRejected()
    {
        using var storage = await SendAsync(Token("notification.tenant-storage.manage", null), Notice(null));
        using var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = JsonContent.Create(Notice(null)) };
        request.Headers.Add("X-Platform-Delivery-KeyId", "development-platform");
        request.Headers.Add("X-Platform-Delivery-Credential", new string('a', 64));
        using var legacy = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, storage.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, legacy.StatusCode);
    }

    private async Task<HttpResponseMessage> SendAsync(string token, object notice)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Path) { Content = JsonContent.Create(notice) };
        request.Headers.Authorization = new("Bearer", token);
        return await client.SendAsync(request);
    }

    private static object Notice(Guid? tenantId) => new
    {
        eventId = Guid.NewGuid(), topicCode = "TENANT_STATUS_CHANGED", tenantId, title = "Có yêu cầu cần duyệt", body = "Mở hàng đợi để xem.",
        objectType = "TENANT", objectId = Guid.NewGuid(), recipientAccountIds = new[] { Guid.NewGuid() }
    };

    private static string Token(string scope, Guid? tenantId)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var claims = new Dictionary<string, object>
        {
            ["sub"] = "platform-tenant-service", ["service"] = "platform-tenant-service", ["scope"] = scope,
            ["jti"] = Guid.NewGuid().ToString("D"), ["iat"] = now, ["nbf"] = now, ["exp"] = now + 120
        };
        if (tenantId is { } tenant)
            claims["tenant_id"] = tenant.ToString("D");
        return new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "integration-platform", Audience = "notification-service", TokenType = "JWT", Claims = claims,
            SigningCredentials = new(new RsaSecurityKey(IntegrationWebApplicationFactory.PlatformKey) { KeyId = "integration-platform-kid" }, SecurityAlgorithms.RsaSha256)
        });
    }
}
