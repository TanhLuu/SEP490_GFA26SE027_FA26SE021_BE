using BizConnect.B2BNetworking.Application.Common;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using BizConnect.B2BNetworking.Infrastructure.External;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class PrivateAuthorityClientRegressionTests
{
    [Fact, Trait("Category", "CleanupRegression")]
    public async Task Grpc_and_http_use_valid_signed_service_credentials()
    {
        using var rsa = RSA.Create(2048);
        const string destination = "company-membership-service";
        var tenant = Guid.NewGuid();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"B2BAuthorities:{destination}:BaseUrl"] = "https://authority.test/",
            [$"B2BAuthorities:{destination}:AllowedAuthority"] = "authority.test",
            ["B2BServiceAuthentication:Issuer"] = "cleanup-test",
            ["B2BServiceAuthentication:KeyId"] = "test-key",
            ["B2BServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        using var handler = new CaptureHandler();
        using var http = new HttpClient(handler);
        var client = new PrivateAuthorityClient(http, config);
        var (endpoint, token) = client.GetGrpcContext(destination, "tenant_id", tenant);
        Assert.Equal(new Uri("https://authority.test/"), endpoint);
        await ValidateAsync(token);
        var response = await client.GetAsync<Dictionary<string, bool>>(destination, "api/internal/probe", "tenant_id", tenant, default);
        Assert.True(response["ok"]);
        Assert.Equal(new Uri("https://authority.test/api/internal/probe"), handler.Uri);
        Assert.Equal("Bearer", handler.Scheme);
        await ValidateAsync(Assert.IsType<string>(handler.Token));

        async Task ValidateAsync(string credential)
        {
            var result = await new JsonWebTokenHandler().ValidateTokenAsync(credential, new TokenValidationParameters
            {
                ValidIssuer = "cleanup-test",
                ValidAudience = destination,
                IssuerSigningKey = new RsaSecurityKey(rsa),
                RequireExpirationTime = true,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true
            });
            Assert.True(result.IsValid, result.Exception?.GetType().Name);
            Assert.Equal(tenant.ToString("D"), result.Claims["tenant_id"]);
            Assert.Equal("b2b.lookup.read", result.Claims["scope"]);
        }
    }

    [Theory, Trait("Category", "CleanupRegression")]
    [InlineData("https://wrong.test/", "authority.test")]
    [InlineData("https://authority.test/private/", "authority.test")]
    [InlineData("http://authority.test/", "authority.test")]
    public void Invalid_destination_is_rejected(string url, string allowed)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["B2BAuthorities:company:BaseUrl"] = url,
            ["B2BAuthorities:company:AllowedAuthority"] = allowed
        }).Build();
        using var http = new HttpClient();
        var error = Assert.Throws<RequestFailure>(() => new PrivateAuthorityClient(http, config).GetGrpcContext("company"));
        Assert.Equal(503, error.Status);
        Assert.Equal("B2B_AUTHORITY_UNAVAILABLE", error.Code);
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public Uri? Uri { get; private set; }
        public string? Scheme { get; private set; }
        public string? Token { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri;
            Scheme = request.Headers.Authorization?.Scheme;
            Token = request.Headers.Authorization?.Parameter;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"ok\":true}", Encoding.UTF8, "application/json")
            });
        }
    }
}
