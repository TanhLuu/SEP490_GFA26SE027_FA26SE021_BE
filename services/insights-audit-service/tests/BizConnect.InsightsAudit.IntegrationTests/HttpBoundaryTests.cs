using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.API.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.InsightsAudit.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class HttpBoundaryTests(DatabaseFixture f)
{
    private sealed class LiveIam(Guid account,Guid tenant):HttpMessageHandler
    {
        public bool Allowed=true;public bool Offline;public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            if(request.Content?.Headers.ContentType?.MediaType=="application/grpc")
                return Task.FromResult(Reconciliation.Wire.Rpc(code:Grpc.Core.StatusCode.Unimplemented));
            Calls++;if(Offline)throw new HttpRequestException("Dependency unavailable.");
            Assert.NotNull(request.Headers.Authorization);Assert.True(request.Headers.Contains("X-Correlation-Id"));
            object data=request.RequestUri!.AbsolutePath.EndsWith("/me",StringComparison.Ordinal)?new{accountId=account,status="ACTIVE",emailVerifiedAt=DateTimeOffset.UtcNow}:
                new{scopeType="TENANT",scopeId=tenant,roles=Allowed?new[]{new{code="ASSOCIATION_ADMIN",type="SYSTEM"}}:[],permissions=Allowed?new[]{"INSIGHTS_REPORT_READ","INSIGHTS_AUDIT_READ","INSIGHTS_EXPORT"}:[],mfaVerified=true};
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(data),System.Text.Encoding.UTF8,"application/json")});
        }
    }
    private WebApplicationFactory<Program> Factory(string environment,Dictionary<string,string?>? extra=null,LiveIam? iam=null)=>new WebApplicationFactory<Program>().WithWebHostBuilder(b=>{
        b.UseEnvironment(environment);var settings=new Dictionary<string,string?>{{"ConnectionStrings:DefaultConnection",f.Connection},{"TenantSchemas:Mode","Shared"},{"Exports:WorkerEnabled","false"},{"Exports:Root",f.Root},
            {"EngagementAutomation:Enabled","false"},{"OwnerSync:Schedule:Enabled","false"},
            {"OwnerSync:iam-service:BaseUrl",null},{"OwnerSync:platform-tenant-service:BaseUrl",null}};
        if(extra is not null)foreach(var value in extra)settings[value.Key]=value.Value;
        foreach(var setting in settings)b.UseSetting(setting.Key,setting.Value);
        b.ConfigureAppConfiguration((_,c)=>c.AddInMemoryCollection(settings));
        if(iam is not null)b.ConfigureServices(s=>s.AddTransient(sp=>new IamUserAuthority(new HttpClient(iam,false),sp.GetRequiredService<IConfiguration>())));
    });
    [Fact] public async Task ApiRegistersStringEnumsWithoutChangingJsonNames()
    {
        await using var host=Factory("Testing");
        var options=host.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>>().Value.JsonSerializerOptions;
        Assert.Contains(options.Converters,c=>c is System.Text.Json.Serialization.JsonStringEnumConverter);
        var json=JsonSerializer.Serialize(new { Status=BizConnect.InsightsAudit.Domain.ExportJobStatus.READY },options);
        Assert.Equal("{\"status\":\"READY\"}",json);
    }
    [Fact] public async Task HealthDocsAndPublicBoundary_DoNotExposeInternalIngestOrTrustFakeHeaders()
    {
        await using var production=Factory("Production");using var client=production.CreateClient(new(){AllowAutoRedirect=false});
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health/live")).StatusCode);Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health/ready")).StatusCode);
        foreach(var path in new[]{"/swagger/v1/swagger.json","/swagger/index.html","/docs","/redoc","/api/internal/insights/ingest"})Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Role","SUPER_ADMIN");client.DefaultRequestHeaders.Add("X-Tenant",Guid.NewGuid().ToString());client.DefaultRequestHeaders.Add("X-Permission","INSIGHTS_AUDIT_READ");
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/admin/insights/audit?start=2026-10-08T00:00:00Z&end=2026-10-09T00:00:00Z")).StatusCode);
        await using var broken=Factory("Testing",new(){{"ConnectionStrings:DefaultConnection","Host=127.0.0.1;Port=1;Database=insights_audit_db;Username=test;Timeout=1"}});using var offline=broken.CreateClient();
        Assert.Equal(HttpStatusCode.OK,(await offline.GetAsync("/health/live")).StatusCode);Assert.Equal(HttpStatusCode.ServiceUnavailable,(await offline.GetAsync("/health/ready")).StatusCode);
        await using var development=Factory("Development");using var docs=development.CreateClient();using var json=JsonDocument.Parse(await docs.GetStringAsync("/swagger/v1/swagger.json"));
        Assert.True(json.RootElement.GetProperty("paths").TryGetProperty("/api/insights/tenants/{tenantId}/engagement",out _));
        Assert.DoesNotContain(json.RootElement.GetProperty("paths").EnumerateObject(),x=>x.Name.Contains("/internal/"));
    }
    [Fact] public async Task Rs256Identity_IsFollowedByLiveIamRevocationScopeAndDependencyChecks()
    {
        using var rsa=RSA.Create(2048);var account=Guid.NewGuid();var tenant=Guid.NewGuid();var iam=new LiveIam(account,tenant);
        var settings=new Dictionary<string,string?>{{"InsightsUserAuthentication:Issuer","urn:iam:test"},{"InsightsUserAuthentication:Audience","bizconnect"},{"InsightsUserAuthentication:KeyId","iam-test"},{"InsightsUserAuthentication:PublicKeyPem",rsa.ExportSubjectPublicKeyInfoPem()},{"InsightsUserAuthentication:IamBaseUrl","https://iam.example/"},{"InsightsUserAuthentication:AllowedAuthority","iam.example"}};
        await using var host=Factory("Testing",settings,iam);using var client=host.CreateClient(new(){AllowAutoRedirect=false});
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();var token=new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor{
            Issuer="urn:iam:test",Audience="bizconnect",SigningCredentials=new(new RsaSecurityKey(rsa){KeyId="iam-test"},SecurityAlgorithms.RsaSha256),
            Claims=new Dictionary<string,object>{{"sub",account.ToString()},{"sid",Guid.NewGuid().ToString()},{"sst",Guid.NewGuid().ToString()},{"jti",Guid.NewGuid().ToString()},{"iat",now},{"nbf",now},{"exp",now+300}}});
        client.DefaultRequestHeaders.Authorization=new("Bearer",token);var correlation=Guid.NewGuid().ToString();client.DefaultRequestHeaders.Add("X-Correlation-Id",correlation);
        var route=$"/api/insights/tenants/{tenant}/reports/MEMBERSHIP?start=2026-10-08T00:00:00Z&end=2026-10-09T00:00:00Z";
        using var response=await client.GetAsync(route);Assert.True(response.StatusCode==HttpStatusCode.OK,await response.Content.ReadAsStringAsync());Assert.Equal(correlation,Assert.Single(response.Headers.GetValues("X-Correlation-Id")));
        Assert.Equal(HttpStatusCode.ServiceUnavailable,(await client.GetAsync(route.Replace(tenant.ToString(),Guid.NewGuid().ToString()))).StatusCode); // Malformed scope response fails closed as 503 below, not a grant.
        iam.Allowed=false;Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(route)).StatusCode);
        iam.Offline=true;Assert.Equal(HttpStatusCode.ServiceUnavailable,(await client.GetAsync(route)).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer","invalid");Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(route)).StatusCode);
    }
}
