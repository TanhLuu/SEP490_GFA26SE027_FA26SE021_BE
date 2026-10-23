using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.MembershipBenefits;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class MemberAllowanceClientTests
{
    private sealed class EnvironmentStub : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private sealed class Capture(Guid tenant, Guid company) : HttpMessageHandler
    {
        public readonly List<string> Paths = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            var jwt = new JsonWebToken(request.Headers.Authorization!.Parameter!);
            Assert.Equal(tenant.ToString("D"), jwt.GetClaim("tenant_id").Value);
            Assert.Equal(company.ToString("D"), jwt.GetClaim("company_id").Value);
            Assert.Equal("b2b-networking-service", jwt.Subject);
            Assert.Equal("membership.benefits.write", jwt.GetClaim("scope").Value);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal(tenant.ToString("D"), body.RootElement.GetProperty("tenantId").GetString());
            return new(HttpStatusCode.OK) { Content = request.RequestUri.AbsolutePath.EndsWith("existing-concurrent")
                ? JsonContent.Create(1) : JsonContent.Create(new MemberBenefitResult(true, 5, 1, 4, null)) };
        }
    }
    [Fact]
    public async Task All_quota_calls_use_new_company_routes_and_keep_signed_tenant_company_and_source_binding()
    {
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
            ["MembershipBenefits:BaseUrl"]="http://localhost:5301/",["MembershipBenefits:AllowedAuthority"]="localhost:5301",
            ["MembershipBenefits:AllowLocalHttp"]="true",["MembershipBenefits:BaselineReferenceBatchSize"]="2",
            ["B2BServiceAuthentication:PrivateKeyPem"]=rsa.ExportPkcs8PrivateKeyPem(),["B2BServiceAuthentication:KeyId"]="test-only",
            ["B2BServiceAuthentication:Issuer"]="https://issuer.test"
        }).Build();
        var tenant=Guid.NewGuid();var company=Guid.NewGuid();using var handler=new Capture(tenant,company);
        using var http=new HttpClient(handler);var client=new MemberBenefitClient(http,config,new EnvironmentStub());
        var request=MemberBenefitGate.Reservation(tenant,company,"B2B_CONNECTION_REQUEST","operation","resource");
        Assert.True((await client.ConsumeAsync(request,default)).Allowed);
        await client.ReleaseAsync(request,default);
        await client.RegisterExistingAsync(tenant,company,"B2B_ACTIVE_BUSINESS_NEED",["legacy"],default);
        Assert.Equal(new[] {"/api/internal/membership-allowances/consume","/api/internal/membership-allowances/release","/api/internal/membership-allowances/existing-concurrent"},handler.Paths);
    }
}
