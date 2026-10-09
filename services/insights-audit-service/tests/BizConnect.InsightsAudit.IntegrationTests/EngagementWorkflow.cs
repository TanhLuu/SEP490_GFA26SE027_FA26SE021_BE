using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Xunit;
namespace BizConnect.InsightsAudit.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class EngagementWorkflow(DatabaseFixture f)
{
    private sealed record Actor(Guid? AccountId,Guid? TenantId,string? Role,IReadOnlySet<string> Permissions):ICurrentActor;
    private sealed class Responses(Guid tenant,Guid company,Guid member,DateTimeOffset time):HttpMessageHandler
    {
        private readonly DateTimeOffset initialTime=time;public DateTimeOffset At=time;public decimal Score=70;public string Risk="LOW";public bool Invalid,Outage;public int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){
            if(request.Content?.Headers.ContentType?.MediaType=="application/grpc")return new(HttpStatusCode.ServiceUnavailable){Version=HttpVersion.Version20};
            Calls++;Assert.Single(request.Headers.GetValues("X-Correlation-Id"));
            Assert.StartsWith("Bearer ",request.Headers.Authorization!.ToString());
            if(request.Method==HttpMethod.Get){
                if(request.RequestUri!.Host=="company.local")return new(HttpStatusCode.OK){Content=JsonContent.Create(new{tenantId=tenant,companyId=company,membershipId=member,membershipActive=true,capturedAt=initialTime})};
                return new(HttpStatusCode.OK){Content=JsonContent.Create(new{tenantId=tenant,companyId=company,attendedEvents=2,respondedSurveys=2,windowStart=initialTime.AddDays(-30),windowEnd=initialTime,capturedAt=initialTime})};
            }
            Assert.Equal(HttpMethod.Post,request.Method);Assert.Equal("/internal/ai/engagement/risk",request.RequestUri!.AbsolutePath);
            Assert.Single(request.Headers.GetValues("Idempotency-Key"));
            using var body=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal(new[]{"activity_captured_at","attended_events","company_id","membership_active","membership_captured_at","membership_id","responded_surveys","tenant_id","window_end","window_start"},body.RootElement.EnumerateObject().Select(x=>x.Name).Order().ToArray());
            if(Outage)return new(HttpStatusCode.ServiceUnavailable);
            if(Invalid)return new(HttpStatusCode.OK){Content=JsonContent.Create(new{tenant_id=tenant,company_id=company})};
            return new(HttpStatusCode.OK){Content=JsonContent.Create(new{tenant_id=tenant,company_id=company,membership_id=member,score=Score,risk_level=Risk,explanation_summary="Permitted participation metadata only.",calculated_at=At,calculation_version="engagement-risk-v1",analysis_id=Guid.NewGuid(),duplicate=false})};
        }
    }
    [Fact] public async Task AuthorizedAiAnalysis_PreservesLatestProjectionScopePrivacyAndFailureSafety()
    {
        var tenant=Guid.NewGuid();var company=Guid.NewGuid();var member=Guid.NewGuid();
        var path=Path.Combine(Path.GetTempPath(),"insights-engagement-test-"+Guid.NewGuid().ToString("N")+".pem");
        using var rsa=RSA.Create(2048);
        try{
            await File.WriteAllTextAsync(path,rsa.ExportPkcs8PrivateKeyPem());
            var values=new Dictionary<string,string?>{["OwnerSync:Issuer"]="engagement-tests",["OwnerSync:KeyId"]="engagement-tests",["OwnerSync:PrivateKeyPath"]=path};
            foreach(var pair in new[]{("company-membership-service","company.local"),("community-event-service","community.local"),("ai-service","ai.local")}){
                values["OwnerSync:"+pair.Item1+":BaseUrl"]="https://"+pair.Item2+"/";values["OwnerSync:"+pair.Item1+":AllowedAuthority"]=pair.Item2;
            }
            using var handler=new Responses(tenant,company,member,f.Clock.Current);using var http=new HttpClient(handler);
            await using var db=f.Open();var store=f.Store(db);var config=new ConfigurationBuilder().AddInMemoryCollection(values).Build();
            var owners=new OwnerProjectionSync(http,config,store,f.Clock);var analyzer=new AiEngagementAnalyzer(http,owners,f.Clock);
            var actor=new Actor(Guid.NewGuid(),tenant,"ASSOCIATION_ADMIN",new HashSet<string>{"INSIGHTS_REPORT_READ"});
            var command=new AnalyzeEngagement(tenant,company,Guid.NewGuid());var useCase=new AnalyzeEngagementHandler(actor,store,analyzer);
            Assert.Equal("APPLIED",await useCase.Handle(command,default));Assert.Equal("REPLAY",await useCase.Handle(command,default));
            handler.At=f.Clock.Current.AddMinutes(-1);handler.Score=20;handler.Risk="HIGH";Assert.Equal("STALE",await useCase.Handle(command,default));
            var before=handler.Calls;await Assert.ThrowsAsync<InsightsFailure>(()=>useCase.Handle(command with{TenantId=Guid.NewGuid()},default));Assert.Equal(before,handler.Calls);
            handler.Invalid=true;await Assert.ThrowsAsync<InsightsFailure>(()=>useCase.Handle(command,default));handler.Invalid=false;
            handler.Outage=true;await Assert.ThrowsAsync<InsightsFailure>(()=>useCase.Handle(command,default));handler.Outage=false;
            handler.Score=101;await Assert.ThrowsAsync<InsightsFailure>(()=>useCase.Handle(command,default));
            var saved=Assert.Single((await store.RisksAsync(tenant,1,50,default)).Items);Assert.Equal(70,saved.Score);Assert.Equal("LOW",saved.RiskLevel);
            var report=await store.ReportAsync(tenant,"ENGAGEMENT",new(f.Clock.Current.AddDays(-1),f.Clock.Current.AddDays(1)),default);
            Assert.Equal("LATEST_AI_PROJECTION",report.Availability);Assert.Equal(70,Assert.Single(report.Current).Value);Assert.Empty(report.Previous);
        }finally{File.Delete(path);}
    }
}
