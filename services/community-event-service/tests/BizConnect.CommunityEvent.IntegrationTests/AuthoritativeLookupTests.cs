using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Surveys;
using BizConnect.CommunityEvent.Application.Voting;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.CommunityEvent.IntegrationTests;
public sealed class AuthoritativeLookupTests
{
    private sealed class Upstream(ContentTestHost host) : HttpMessageHandler
    {
        public RSA Key { get; }=RSA.Create(2048);
        public Guid Valid { get; }=Guid.NewGuid();
        public HashSet<Guid> Allowed { get; }=[];
        public bool Enabled { get; set; }=true;
        public bool WrongTenant { get; set; }
        public HttpStatusCode Status { get; set; }=HttpStatusCode.OK;
        public int Calls { get; private set; }
        public void Configure(IWebHostBuilder b)
        {
            b.UseSetting("PlatformCapabilities:BaseUrl","https://platform.test/");b.UseSetting("PlatformCapabilities:AllowedAuthority","platform.test");
            b.UseSetting("CompanyMembership:BaseUrl","https://company.test/");b.UseSetting("CompanyMembership:AllowedAuthority","company.test");
            b.UseSetting("CommunityLookupServiceAuthentication:Issuer","https://community.tests");b.UseSetting("CommunityLookupServiceAuthentication:KeyId","community-tests");b.UseSetting("CommunityLookupServiceAuthentication:PrivateKeyPem",Key.ExportPkcs8PrivateKeyPem());
            b.ConfigureServices(s=>s.AddHttpClient<CommunityPrivateClient>().ConfigurePrimaryHttpMessageHandler(()=>this));
        }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct)
        {
            Calls++;var audience=r.RequestUri!.Host switch { "platform.test"=>"platform-tenant-service","company.test"=>"company-membership-service",_=>"iam-service" };
            var v=await new JsonWebTokenHandler().ValidateTokenAsync(r.Headers.Authorization!.Parameter,new(){ValidIssuer="https://community.tests",ValidAudience=audience,IssuerSigningKey=new RsaSecurityKey(Key){KeyId="community-tests"},ValidAlgorithms=[SecurityAlgorithms.RsaSha256]});
            Assert.True(v.IsValid);var jwt=(JsonWebToken)v.SecurityToken;
            Assert.Equal("community-event-service",jwt.Subject);Assert.Equal(host.Tenant.ToString(),jwt.GetPayloadValue<string>("tenant_id"));Assert.Equal("community.lookup.read",jwt.GetPayloadValue<string>("scope"));
            Assert.Equal("lookup-tests",r.Headers.GetValues("X-Correlation-Id").Single());
            if(Status!=HttpStatusCode.OK)return new(Status);
            var tenant=WrongTenant?Guid.NewGuid():host.Tenant;object payload;
            if(audience=="platform-tenant-service")payload=new{tenantId=tenant,capabilityCode="VOTING",isEnabled=Enabled,evaluatedAt=DateTimeOffset.UtcNow};
            else
            {
                using var body=JsonDocument.Parse(await r.Content!.ReadAsStringAsync(ct));
                if(audience=="iam-service")payload=new{tenantId=tenant,accounts=body.RootElement.EnumerateArray().Select(x=>new{tenantId=tenant,accountId=x.GetGuid(),isUsable=(x.GetGuid()==Valid || Allowed.Contains(x.GetGuid())),tenantScoped=(x.GetGuid()==Valid || Allowed.Contains(x.GetGuid())),companyId=(Guid?)null}).ToArray()};
                else payload=new{tenantId=tenant,targets=body.RootElement.EnumerateArray().Select(x=>new{type=x.GetProperty("type").GetString(),id=x.GetProperty("id").GetGuid(),isValid=(x.GetProperty("id").GetGuid()==Valid || Allowed.Contains(x.GetProperty("id").GetGuid()))}).ToArray()};
            }
            return new(HttpStatusCode.OK){Content=JsonContent.Create(payload)};
        }
    }
    [Theory]
    [InlineData("MEMBERSHIP_TIER")]
    [InlineData("ORGANIZATION_UNIT")]
    [InlineData("COMPANY")]
    public async Task ArticleAndSurvey_RejectForeignUnknownAndUnavailableTargets(string type)
    {
        await using var h=new ContentTestHost(useMembershipFake:false);using var u=new Upstream(h);h.IntegrationConfigure=u.Configure;
        using var a=await h.InitializeAsync();a.DefaultRequestHeaders.Add("X-Correlation-Id","lookup-tests");
        Task<HttpResponseMessage> Article(Guid id)=>a.PostAsJsonAsync($"/api/tenants/{h.Tenant}/articles",new ArticleWriteRequest("Targeted","Body","TARGETED",Audiences:[new(type,id)]));
        Task<HttpResponseMessage> Survey(Guid id)=>a.PostAsJsonAsync($"/api/tenants/{h.Tenant}/surveys",new SurveyWriteRequest("Targeted",Audiences:[new(type,id)],Questions:[new("Text","TEXT",true,0)]));
        Assert.Equal(HttpStatusCode.Created,(await Article(u.Valid)).StatusCode);Assert.Equal(HttpStatusCode.Created,(await Survey(u.Valid)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await Article(Guid.NewGuid())).StatusCode);Assert.Equal(HttpStatusCode.BadRequest,(await Survey(Guid.NewGuid())).StatusCode);
        u.Status=HttpStatusCode.ServiceUnavailable;Assert.Equal(HttpStatusCode.ServiceUnavailable,(await Article(u.Valid)).StatusCode);Assert.Equal(HttpStatusCode.ServiceUnavailable,(await Survey(u.Valid)).StatusCode);
        u.Status=HttpStatusCode.OK;u.WrongTenant=true;Assert.Equal(HttpStatusCode.ServiceUnavailable,(await Article(u.Valid)).StatusCode);Assert.Equal(HttpStatusCode.ServiceUnavailable,(await Survey(u.Valid)).StatusCode);
    }
    [Fact]
    public async Task AccountTargets_UseOneIamBatchAndRejectUnknownUuid()
    {
        await using var h=new ContentTestHost(useMembershipFake:false);using var u=new Upstream(h);h.IntegrationConfigure=u.Configure;using var a=await h.InitializeAsync();a.DefaultRequestHeaders.Add("X-Correlation-Id","lookup-tests");
        var route=$"/api/tenants/{h.Tenant}/articles";
        Assert.Equal(HttpStatusCode.Created,(await a.PostAsJsonAsync(route,new ArticleWriteRequest("Account","Body","TARGETED",Audiences:[new("ACCOUNT",u.Valid)]))).StatusCode);Assert.Equal(1,u.Calls);
        Assert.Equal(HttpStatusCode.BadRequest,(await a.PostAsJsonAsync(route,new ArticleWriteRequest("Unknown","Body","TARGETED",Audiences:[new("ACCOUNT",Guid.NewGuid())]))).StatusCode);
    }
    [Fact]
    public async Task ExistingTwoHundredAudienceLimit_IsPreservedWithBoundedBatches()
    {
        await using var h=new ContentTestHost(useMembershipFake:false);using var u=new Upstream(h);h.IntegrationConfigure=u.Configure;using var a=await h.InitializeAsync();a.DefaultRequestHeaders.Add("X-Correlation-Id","lookup-tests");
        var ids=Enumerable.Range(0,150).Select(_=>Guid.NewGuid()).ToArray();u.Allowed.UnionWith(ids);
        Assert.Equal(HttpStatusCode.Created,(await a.PostAsJsonAsync($"/api/tenants/{h.Tenant}/articles",new ArticleWriteRequest("Many units","Body","TARGETED",Audiences:ids.Select(x=>new BizConnect.CommunityEvent.Domain.Content.AudienceTarget("ORGANIZATION_UNIT",x)).ToArray()))).StatusCode);
        Assert.Equal(2,u.Calls);
        Assert.Equal(HttpStatusCode.Created,(await a.PostAsJsonAsync($"/api/tenants/{h.Tenant}/surveys",new SurveyWriteRequest("Many units",Audiences:ids.Select(x=>new BizConnect.CommunityEvent.Domain.Surveys.SurveyAudienceInput("ORGANIZATION_UNIT",x)).ToArray(),Questions:[new("Text","TEXT",true,0)]))).StatusCode);
        Assert.Equal(4,u.Calls);
        Assert.Equal(HttpStatusCode.Created,(await a.PostAsJsonAsync($"/api/tenants/{h.Tenant}/articles",new ArticleWriteRequest("Many accounts","Body","TARGETED",Audiences:ids.Select(x=>new BizConnect.CommunityEvent.Domain.Content.AudienceTarget("ACCOUNT",x)).ToArray()))).StatusCode);
        Assert.Equal(6,u.Calls);
    }
    [Fact]
    public async Task Voting_RejectsDisabledWrongTenantAndUnavailablePlatform()
    {
        await using var h=new ContentTestHost();using var u=new Upstream(h);h.IntegrationConfigure=u.Configure;using var a=await h.InitializeAsync();a.DefaultRequestHeaders.Add("X-Correlation-Id","lookup-tests");
        var route=$"/api/tenants/{h.Tenant}/voting-sessions";
        var input=new VotingWriteRequest("Election",DateTimeOffset.UtcNow.AddHours(-1),DateTimeOffset.UtcNow.AddHours(1),"PUBLISHED_AFTER_CLOSE","HIGHEST_VOTES",Options:[new("A"),new("B",1)]);
        Assert.Equal(HttpStatusCode.Created,(await a.PostAsJsonAsync(route,input)).StatusCode);
        u.Enabled=false;Assert.Equal(HttpStatusCode.Forbidden,(await a.PostAsJsonAsync(route,input)).StatusCode);
        u.Enabled=true;u.WrongTenant=true;Assert.Equal(HttpStatusCode.ServiceUnavailable,(await a.PostAsJsonAsync(route,input)).StatusCode);
        u.WrongTenant=false;u.Status=HttpStatusCode.ServiceUnavailable;Assert.Equal(HttpStatusCode.ServiceUnavailable,(await a.PostAsJsonAsync(route,input)).StatusCode);
        u.Status=HttpStatusCode.Unauthorized;Assert.Equal(HttpStatusCode.ServiceUnavailable,(await a.PostAsJsonAsync(route,input)).StatusCode);
    }
}
