using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Xunit;
namespace BizConnect.B2BNetworking.UnitTests;

public sealed class BusinessCardOwnerProfileTests
{
    [Theory]
    [InlineData(false, "ACTIVE", true)]
    [InlineData(true, "ACTIVE", false)]
    [InlineData(false, "SUSPENDED", false)]
    public async Task Only_the_authenticated_accounts_active_IAM_profile_is_used(bool differentAccount, string status, bool allowed)
    {
        var account = Guid.NewGuid();
        using var handler = new ProfileHandler(account, differentAccount, status);
        using var http = new HttpClient(handler);
        using var rsa = RSA.Create(2048);
        var configuration = Configuration(rsa);
        var context = new DefaultHttpContext();
        context.Request.Headers.Authorization = "Bearer synthetic-user-token";
        var source = new BusinessCardOwnerProfile(new PrivateAuthorityClient(http, configuration), new HttpContextAccessor { HttpContext = context }, http);
        if (allowed) Assert.Equal("Tên từ IAM", await source.NameAsync(account, default));
        else Assert.Equal("BUSINESS_CARD_PROFILE_UNAVAILABLE", (await Assert.ThrowsAsync<RequestFailure>(() => source.NameAsync(account, default))).Code);
        Assert.Equal("https://iam.example.test/api/accounts/me", handler.Url);
        Assert.Equal("Bearer synthetic-user-token", handler.Authorization);
    }

    [Fact]
    public async Task Missing_user_bearer_and_wrong_authority_never_send_a_profile_request()
    {
        var account = Guid.NewGuid();
        using var handler = new ProfileHandler(account, false, "ACTIVE");
        using var http = new HttpClient(handler);
        using var rsa = RSA.Create(2048);
        var configuration = Configuration(rsa);
        var context = new DefaultHttpContext();
        var source = new BusinessCardOwnerProfile(new PrivateAuthorityClient(http, configuration), new HttpContextAccessor { HttpContext = context }, http);
        Assert.Equal(401, (await Assert.ThrowsAsync<RequestFailure>(() => source.NameAsync(account, default))).Status);
        context.Request.Headers.Authorization = "Bearer synthetic-user-token";
        configuration["B2BAuthorities:iam-service:AllowedAuthority"] = "untrusted.example.test";
        Assert.Equal(503, (await Assert.ThrowsAsync<RequestFailure>(() => source.NameAsync(account, default))).Status);
        Assert.Null(handler.Url);
    }

    private static IConfigurationRoot Configuration(RSA rsa) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["B2BAuthorities:iam-service:BaseUrl"] = "https://iam.example.test",
        ["B2BAuthorities:iam-service:AllowedAuthority"] = "iam.example.test",
        ["B2BServiceAuthentication:Issuer"] = "synthetic-b2b",
        ["B2BServiceAuthentication:KeyId"] = "synthetic-key",
        ["B2BServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
    }).Build();

    private sealed class ProfileHandler(Guid account, bool differentAccount, string status) : HttpMessageHandler
    {
        public string? Url; public string? Authorization;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Url = request.RequestUri?.AbsoluteUri; Authorization = request.Headers.Authorization?.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { accountId = differentAccount ? Guid.NewGuid() : account, displayName = "Tên từ IAM", status })
            });
        }
    }
}
