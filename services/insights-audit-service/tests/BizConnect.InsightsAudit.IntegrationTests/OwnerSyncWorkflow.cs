using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;
namespace BizConnect.InsightsAudit.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class OwnerSyncWorkflow(DatabaseFixture f)
{
    private sealed class OwnerHandler(RSA publicKey,OwnerMetric metric,OwnerEvidence evidence):HttpMessageHandler
    {
        public readonly HashSet<string> Correlations=[];
        public int Calls;
        public bool UnknownField;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){
            // The real adapter tries gRPC first. This fixture explicitly models an older REST-only owner.
            if(request.Content?.Headers.ContentType?.MediaType=="application/grpc")
                return Reconciliation.Wire.Rpc(code:Grpc.Core.StatusCode.Unimplemented);
            Calls++;Assert.Equal(HttpMethod.Get,request.Method);
            Assert.Equal("localhost",request.RequestUri!.Host);
            Correlations.Add(request.Headers.GetValues("X-Correlation-Id").Single());
            var validated=await new JsonWebTokenHandler().ValidateTokenAsync(request.Headers.Authorization!.Parameter,new(){
                ValidateIssuer=true,ValidIssuer="insights-tests",ValidateAudience=true,ValidAudience="company-membership-service",
                ValidateIssuerSigningKey=true,IssuerSigningKey=new RsaSecurityKey(publicKey){KeyId="insights-test",CryptoProviderFactory=new(){CacheSignatureProviders=false}},
                ValidAlgorithms=[SecurityAlgorithms.RsaSha256],ValidateLifetime=true,ClockSkew=TimeSpan.Zero});
            Assert.True(validated.IsValid);var token=Assert.IsType<JsonWebToken>(validated.SecurityToken);
            Assert.Equal("insights-audit-service",token.Subject);Assert.Equal(metric.TenantId.ToString("D"),token.GetPayloadValue<string>("tenant"));
            Assert.Equal("insights.read",token.GetPayloadValue<string>("scope"));
            if(UnknownField)return new(HttpStatusCode.OK){Content=JsonContent.Create(new[]{new{unexpected="Private content never accepted"}})};
            return new(HttpStatusCode.OK){Content=request.RequestUri.AbsolutePath.EndsWith("snapshot",StringComparison.Ordinal)?JsonContent.Create(new[]{metric}):JsonContent.Create(new EvidencePage([evidence],null))};
        }
    }
    [Fact]public async Task SignedOwnerSync_EnforcesContractScopeCorrelationAndDurableReplay()
    {
        var tenant=Guid.NewGuid();var day=BizConnect.Time.VietnamTime.DayStart(f.Clock.Current);
        var metric=f.Metric(tenant) with{PeriodStart=day,PeriodEnd=day.AddDays(1)};var evidence=f.Evidence(tenant) with{EventType="company-membership-service.membership-history.v1"};
        var path=Path.Combine(Path.GetTempPath(),"insights-test-key-"+Guid.NewGuid().ToString("N")+".pem");
        using var key=RSA.Create(2048);using var publicKey=RSA.Create();publicKey.ImportParameters(key.ExportParameters(false));
        try{
            await File.WriteAllTextAsync(path,key.ExportPkcs8PrivateKeyPem());
            var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
                ["OwnerSync:Issuer"]="insights-tests",["OwnerSync:KeyId"]="insights-test",["OwnerSync:PrivateKeyPath"]=path,
                ["OwnerSync:AllowLocalHttp"]="true",["ASPNETCORE_ENVIRONMENT"]="Development",
                ["OwnerSync:company-membership-service:BaseUrl"]="http://localhost:42000/",["OwnerSync:company-membership-service:AllowedAuthority"]="localhost:42000"}).Build();
            using var handler=new OwnerHandler(publicKey,metric,evidence);using var http=new HttpClient(handler);
            await using var db=f.Open();var sync=new OwnerProjectionSync(http,config,f.Store(db),TimeProvider.System);
            var first=await sync.RunAsync(metric.Producer,tenant,metric.PeriodStart,metric.PeriodEnd,10,default);
            Assert.Equal(1,first.Snapshots);Assert.Equal(1,first.Evidence);
            // Evidence and metric reconciliation are independently retriable operations.
            Assert.Equal(2,handler.Correlations.Count);Assert.All(handler.Correlations,x=>Assert.True(Guid.TryParse(x,out _)));
            Assert.Equal(0,(await sync.RunAsync(metric.Producer,tenant,metric.PeriodStart,metric.PeriodEnd,10,default)).Evidence);
            Assert.Equal(1,await db.AuditEvents.CountAsync(x=>x.AuditEventId==evidence.EventId));
            var calls=handler.Calls;await Assert.ThrowsAsync<InsightsFailure>(()=>sync.RunAsync(metric.Producer,null,metric.PeriodStart,metric.PeriodEnd,10,default));Assert.Equal(calls,handler.Calls);
            handler.UnknownField=true;await Assert.ThrowsAsync<InsightsFailure>(()=>sync.RunAsync(metric.Producer,tenant,metric.PeriodStart,metric.PeriodEnd,10,default));
            Assert.Equal(1,await db.MetricSnapshots.CountAsync(x=>x.TenantId==tenant));
        }finally{File.Delete(path);}
    }
}
