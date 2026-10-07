using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class CompanyOwnerClientTests
{
    private sealed class Handler(CompanyOwnerAccessCommand expected) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://iam.example.test/api/internal/company/owner-access", request.RequestUri!.AbsoluteUri);
            var body = await request.Content!.ReadFromJsonAsync<CompanyOwnerAccessCommand>(cancellationToken: ct);
            Assert.Equal(expected, body);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            var token = new JsonWebToken(request.Headers.Authorization!.Parameter!);
            Assert.Equal("company-membership-service", token.Subject);
            Assert.Equal("iam-service", Assert.Single(token.Audiences));
            Assert.Equal("RS256", token.Alg); Assert.Equal("test-company-key", token.Kid);
            Assert.Equal("iam.company-owner.manage", token.GetPayloadValue<string>("scope"));
            Assert.Equal(expected.CompanyId, Guid.Parse(token.GetPayloadValue<string>("company_id")));
            Assert.False(token.TryGetPayloadValue<string>("sid", out _));
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new CompanyOwnerAccessResult("ACTIVE", false, Guid.NewGuid())) };
        }
    }

    [Fact]
    public async Task Sends_exact_company_command_using_company_scoped_machine_JWT_and_fails_closed_on_wrong_destination()
    {
        using var key = RSA.Create(2048);
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["IamOwnerProvisioning:BaseUrl"] = "https://iam.example.test/",
            ["IamOwnerProvisioning:AllowedAuthority"] = "iam.example.test",
            ["IamCompanyServiceAuthentication:Issuer"] = "https://company.machine.test",
            ["IamCompanyServiceAuthentication:KeyId"] = "test-company-key",
            ["IamCompanyServiceAuthentication:PrivateKeyPem"] = key.ExportPkcs8PrivateKeyPem()
        }).Build();
        var command = new CompanyOwnerAccessCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1);
        using var handler = new Handler(command);
        using var consumer = new IamCompanyOwnerClient(new HttpClient(handler), new(settings, TimeProvider.System), settings);
        Assert.Equal("ACTIVE", (await consumer.ExecuteAsync(command, default)).State);
        settings["IamOwnerProvisioning:BaseUrl"] = "https://another.example.test/";
        Assert.Equal("IAM_OWNER_DESTINATION_NOT_CONFIGURED", (await Assert.ThrowsAsync<BusinessException>(
            () => consumer.ExecuteAsync(command, default))).Code);
        Assert.Equal(1, handler.Calls);
    }
}
