using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
public sealed class UserBoundaryAssertions(PostgreSqlFixture fixture)
{
    public async Task ProductionUserAdapterUsesLiveIamAndNeverIdentityHeaders()
    {
        await using var database=await fixture.CreateDatabaseAsync();using var key=RSA.Create(2048);
        var account=Guid.NewGuid();var tenant=BillingApi.TenantA;
        using var handler=new IamTransport(account,tenant);
        await using var factory=new WebApplicationFactory<Program>().WithWebHostBuilder(builder=>
        {
            builder.UseEnvironment("Testing");builder.UseSetting("ConnectionStrings:DefaultConnection",database.ConnectionString);
            builder.UseSetting("BillingUserAuthentication:Issuer","https://localhost:5100");builder.UseSetting("BillingUserAuthentication:Audience","bizconnect.local");
            builder.UseSetting("BillingUserAuthentication:KeyId","controlled-iam");builder.UseSetting("BillingUserAuthentication:PublicKeyPem",key.ExportSubjectPublicKeyInfoPem());
            builder.UseSetting("BillingUserAuthentication:IamBaseUrl","https://localhost:5100");
            builder.ConfigureServices(services=>services.AddHttpClient<IBillingIdentityVerifier,IamBillingIdentityVerifier>().ConfigurePrimaryHttpMessageHandler(()=>handler));
        });
        using var client=factory.CreateClient(new(){AllowAutoRedirect=false});
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token=new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor {SigningCredentials=new(new RsaSecurityKey(key){KeyId="controlled-iam"},SecurityAlgorithms.RsaSha256),
            Claims=new Dictionary<string,object>{["iss"]="https://localhost:5100",["aud"]="bizconnect.local",["sub"]=account.ToString(),["sid"]=Guid.NewGuid().ToString(),["sst"]=Guid.NewGuid().ToString(),["jti"]=Guid.NewGuid().ToString(),["iat"]=now,["nbf"]=now,["exp"]=now+900}});
        var selector="&iamScopeType=TENANT&iamScopeId="+tenant;
        var path="/api/billing/charge-rules?tenantId="+tenant+selector;
        client.DefaultRequestHeaders.Add("X-Role","SUPER_ADMIN");client.DefaultRequestHeaders.Add("X-User-Id",account.ToString());client.DefaultRequestHeaders.Add("X-Tenant-Id",tenant.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",token);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync(path)).StatusCode);Assert.Equal(2,handler.Calls);
        var overview = "/api/billing/invoices/overview?tenantId=" + tenant;
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(overview)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(overview + selector)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/billing/invoices/overview?tenantId=" + BillingApi.TenantB + selector)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/billing/charge-rules?tenantId="+BillingApi.TenantB+selector)).StatusCode);
        foreach(var role in new[]{"BUSINESS_OWNER","CUSTOM"}) {
            handler.Role=role=="CUSTOM"?"CUSTOM_FINANCE":role;handler.Kind=role=="CUSTOM"?"CUSTOM":"SYSTEM";
            Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync(overview + selector)).StatusCode);
        }
        handler.Role="ASSOCIATION_ADMIN";handler.Kind="SYSTEM";handler.Status=HttpStatusCode.Unauthorized;
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);
        handler.Status=HttpStatusCode.ServiceUnavailable;
        using var unavailable=await client.GetAsync(path);Assert.Equal(HttpStatusCode.ServiceUnavailable,unavailable.StatusCode);
        var body=await unavailable.Content.ReadAsStringAsync();Assert.Contains("IAM_DEPENDENCY_UNAVAILABLE",body);Assert.DoesNotContain(token,body);Assert.DoesNotContain("StackTrace",body);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health")).StatusCode);
        handler.Status=HttpStatusCode.OK;
        client.DefaultRequestHeaders.Authorization=new("Bearer","not-a-token");var calls=handler.Calls;
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(path)).StatusCode);Assert.Equal(calls,handler.Calls);
    }
    private sealed class IamTransport(Guid account,Guid tenant):HttpMessageHandler
    {
        public int Calls;public string Role="ASSOCIATION_ADMIN",Kind="SYSTEM";public HttpStatusCode Status=HttpStatusCode.OK;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            if(request.Content?.Headers.ContentType?.MediaType=="application/grpc")
            {
                var response=new HttpResponseMessage(HttpStatusCode.OK){Version=HttpVersion.Version20,Content=new ByteArrayContent([])};
                response.Content.Headers.ContentType=new("application/grpc");response.TrailingHeaders.Add("grpc-status","12");
                return Task.FromResult(response); // Explicitly exercise the real verifier's REST fallback.
            }
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(request.RequestUri!.Query);
            var scopeType = query.TryGetValue("scopeType", out var type) ? type.ToString() : "PLATFORM";
            Guid? scopeId = query.TryGetValue("scopeId", out var value) && Guid.TryParse(value, out var selected) ? selected : null;
            Calls++;object payload=request.RequestUri.AbsolutePath.EndsWith("permissions",StringComparison.Ordinal)
                ?new{scopeType,scopeId,roles=scopeType == "TENANT" && scopeId == tenant ? new[]{new{code=Role,type=Kind}} : [],permissions=Array.Empty<string>(),mfaVerified=true}
                :new{accountId=account,status="ACTIVE",emailVerifiedAt=DateTimeOffset.UtcNow};
            return Task.FromResult(new HttpResponseMessage(Status){Content=JsonContent.Create(payload)});
        }
    }
}
