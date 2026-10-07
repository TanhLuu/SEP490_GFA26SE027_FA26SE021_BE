using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.PlatformTenant.Application.Features.Community.Queries;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
namespace BizConnect.PlatformTenant.IntegrationTests;
public sealed class CommunityCapabilityTests
{
    [Fact]
    public async Task PrivateRead_UsesPlanOverridePreferenceTenantAndCurrentTerm_WithoutWrites()
    {
        using var signer=new CommunityTestSigner();
        using var original=new PlatformTenantWebApplicationFactory(true);
        using var host=original.WithWebHostBuilder(b=> { foreach(var x in signer.Settings) b.UseSetting(x.Key,x.Value); });
        using var client=host.CreateClient();
        using var scope=host.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        var at=original.Clock.GetUtcNow();
        var f=FeatureDefinition.Create("VOTING","Voting",null,CatalogStatus.ACTIVE);
        var p=PlatformPlan.Create("VOTE_"+Guid.NewGuid().ToString("N"),"Voting",null,CatalogStatus.ACTIVE,at);
        var v=PlanVersion.Create(p.PlanId,1,1,"VND",BillingPeriod.MONTHLY,at.AddDays(-1),null,at,[(f.FeatureId,true)],[]);
        var t=Tenant.CreatePending(Guid.NewGuid(),"V_"+Guid.NewGuid().ToString("N"),"Voting","UTC","en",Guid.NewGuid(),at);
        t.StartProvisioning(at);t.Activate(at);
        var s=TenantSubscription.CreateInitial(t.TenantId,v.PlanVersionId,BillingPeriod.MONTHLY,at);
        s.ConfirmVerifiedPayment(Guid.NewGuid(),at);s.Activate(at,BillingPeriod.MONTHLY);
        db.AddRange(f,p,v,t,s);await db.SaveChangesAsync();
        async Task<bool> Read(Guid tenant)
        {
            client.DefaultRequestHeaders.Authorization=new("Bearer",signer.Token(tenant,"platform-tenant-service"));
            var r=await client.GetAsync($"/api/internal/community/tenants/{tenant}/capabilities/voting");
            Assert.Equal(HttpStatusCode.OK,r.StatusCode);
            var result=(await r.Content.ReadFromJsonAsync<VotingCapability>())!;
            Assert.Equal(tenant,result.TenantId);Assert.Equal("VOTING",result.CapabilityCode);
            Assert.True(r.Headers.CacheControl?.NoStore);return result.IsEnabled;
        }
        Assert.True(await Read(t.TenantId));Assert.False(await Read(Guid.NewGuid()));
        var tv=t.Version;var sv=s.Version;
        var pref=TenantSetting.Create(t.TenantId,TenantFeaturePreferences.Key("VOTING"),"false",TenantSettingValueType.BOOLEAN,at);
        db.Add(pref);await db.SaveChangesAsync();Assert.False(await Read(t.TenantId));
        db.Remove(pref);db.Add(TenantFeatureOverride.Create(t.TenantId,f.FeatureId,false,"Disable",at,at.AddHours(1),Guid.NewGuid(),at));
        await db.SaveChangesAsync();Assert.False(await Read(t.TenantId));
        original.Clock.SetUtcNow(at.AddHours(2));Assert.True(await Read(t.TenantId));
        original.Clock.SetUtcNow(s.EndsAt);Assert.False(await Read(t.TenantId));
        original.Clock.SetUtcNow(at);t.Suspend("Suspended",Guid.NewGuid(),at);await db.SaveChangesAsync();Assert.False(await Read(t.TenantId));
        Assert.Equal(tv+1,t.Version);Assert.Equal(sv,s.Version);
    }
    [Fact]
    public async Task PrivateRead_RejectsUserForeignServiceWrongAudienceScopeAndTenantHeaders()
    {
        using var signer=new CommunityTestSigner();using var original=new PlatformTenantWebApplicationFactory(true);
        using var host=original.WithWebHostBuilder(b=> { foreach(var x in signer.Settings) b.UseSetting(x.Key,x.Value); });
        using var c=host.CreateClient();var tenant=Guid.NewGuid();var route=$"/api/internal/community/tenants/{tenant}/capabilities/voting";
        c.DefaultRequestHeaders.Add("X-Role","SUPER_ADMIN");c.DefaultRequestHeaders.Add("X-Tenant-Id",tenant.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync(route)).StatusCode);
        foreach(var token in new[]{signer.Token(tenant,"iam-service"),signer.Token(tenant,"platform-tenant-service",scope:"admin"),signer.Token(tenant,"platform-tenant-service",subject:"company-membership-service"),signer.Token(tenant,"platform-tenant-service",user:true)})
        { c.DefaultRequestHeaders.Authorization=new("Bearer",token);Assert.Equal(HttpStatusCode.Unauthorized,(await c.GetAsync(route)).StatusCode); }
        c.DefaultRequestHeaders.Authorization=new("Bearer",signer.Token(Guid.NewGuid(),"platform-tenant-service"));Assert.Equal(HttpStatusCode.Forbidden,(await c.GetAsync(route)).StatusCode);
    }
}
