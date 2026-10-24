using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class EngagementAssessmentFactsTests
{
    private static readonly DateTimeOffset Now=new(2026,10,24,8,10,0,TimeSpan.Zero);
    private sealed class Clock:TimeProvider {public override DateTimeOffset GetUtcNow()=>Now;}
    private sealed class DisabledPackage:IInsightsPackagePolicy
    {public Task RequireAsync(Guid tenant,string code,CancellationToken ct)=>Task.FromException(new InsightsFailure(403,"PACKAGE_CAPABILITY_DISABLED"));}
    private sealed class Handler:HttpMessageHandler
    {
        public Guid Tenant=Guid.NewGuid(),Company=Guid.NewGuid(),Membership=Guid.NewGuid();
        public bool Foreign;public List<string> Sources=[];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            var source=request.RequestUri!.Host;Sources.Add(source);Assert.NotEqual("iam",source);Assert.Equal("Bearer",request.Headers.Authorization?.Scheme);
            var query=QueryHelpers.ParseQuery(request.RequestUri.Query);
            Assert.Equal(Tenant.ToString("D"),query["tenantId"]);
            if(source=="billing")return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable){Content=JsonContent.Create(new{code="SOURCE_UNAVAILABLE"})});
            var start=DateTimeOffset.Parse(query["start"]!);var end=DateTimeOffset.Parse(query["end"]!);
            var codes=MemberAssessmentContract.Codes;
            var signals=codes.ToDictionary(c=>c,_=>0m);var availability=codes.ToDictionary(c=>c,_=>true);
            var opportunities=new Dictionary<string,decimal>{{"EVENTS_ATTENDED",0},{"COMMUNITY_PARTICIPATIONS",2}};
            if(source=="community")availability["EVENTS_ATTENDED"]=false;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=JsonContent.Create(new{
                tenantId=Foreign&&source=="b2b"?Guid.NewGuid():Tenant,companyId=Company,windowStart=start,windowEnd=end,capturedAt=Now,signals,membershipId=Membership,
                availability,opportunityCounts=opportunities,renewal=new{status="ACTIVE",endsAt=Now.AddDays(30),renewed=false},
                membershipPeriods=new[]{new{start,end,packageId=Guid.NewGuid()}},context=new{companyName="Doanh nghiệp kiểm thử",industries=new[]{"Logistics"},activeSellPosts=0}
            })});
        }
    }
    [Fact] public async Task FactsExcludeLoginWeightsAndUnavailableOpportunitiesAndDoNotReadFinanceWithoutPermission()
    {
        var handler=new Handler();using var client=new HttpClient(handler);var key=Path.GetTempFileName();
        try {
            using var rsa=RSA.Create(2048);File.WriteAllText(key,rsa.ExportPkcs8PrivateKeyPem());
            var entries=new Dictionary<string,string?>{{"OwnerSync:Issuer","facts-tests"},{"OwnerSync:KeyId","facts-tests"},{"OwnerSync:PrivateKeyPath",key}};
            foreach(var (service,host) in new[]{("company-membership-service","company"),("community-event-service","community"),("b2b-networking-service","b2b"),("billing-payment-service","billing")})
            {entries[$"OwnerSync:{service}:BaseUrl"]=$"https://{host}/";entries[$"OwnerSync:{service}:AllowedAuthority"]=host;}
            var owner=new OwnerProjectionSync(client,new ConfigurationBuilder().AddInMemoryCollection(entries).Build(),null!,new Clock());
            var reader=new EngagementAssessmentFacts(owner,new Clock());var basic=await reader.ReadAsync(handler.Tenant,handler.Company,false,Guid.NewGuid(),default);
            Assert.Equal(4,basic.Activities.Count);Assert.DoesNotContain(basic.Activities,x=>x.Code=="OWNER_SIGNED_IN");
            Assert.False(basic.Activities.Single(x=>x.Code=="EVENTS_ATTENDED").Available);
            Assert.DoesNotContain("billing",handler.Sources);Assert.Null(basic.OverdueInvoices);
            var disabled=await new EngagementAssessmentFacts(owner,new Clock(),new DisabledPackage()).ReadAsync(handler.Tenant,handler.Company,false,Guid.NewGuid(),default);
            Assert.All(disabled.Activities,a=>Assert.False(a.Available));
            var finance=await reader.ReadAsync(handler.Tenant,handler.Company,true,Guid.NewGuid(),default);
            Assert.Contains("billing",handler.Sources);Assert.Null(finance.OverdueInvoices);
            handler.Foreign=true;Assert.Equal("SOURCE_CONTRACT_INVALID",(await Assert.ThrowsAsync<InsightsFailure>(()=>reader.ReadAsync(handler.Tenant,handler.Company,false,Guid.NewGuid(),default))).Code);
        } finally {File.Delete(key);}
    }
}
