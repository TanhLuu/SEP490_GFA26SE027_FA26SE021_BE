using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class BusinessPostExpiryTests
{
    private sealed class Clock : IClock { public DateTimeOffset UtcNow { get; set; } = new(2026, 10, 19, 0, 0, 0, TimeSpan.Zero); }
    private static HttpClient Client(FoundationFactory f, Guid company, string role = "BUSINESS_OWNER") {
        var client = f.CreateClient(); client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", FoundationFactory.Token(company, role: role)); return client;
    }
    private static string Path(Guid company) => $"/api/companies/{company}/b2b/needs";
    private static async Task Seed(FoundationFactory f, Guid company, Guid tenant) {
        await f.SendAsync(FoundationFactory.Company(company)); await f.SendAsync(FoundationFactory.Membership(tenant, company));
    }
    private static async Task<T> Read<T>(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK) {
        Assert.True(response.StatusCode == status, await response.Content.ReadAsStringAsync()); return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private static async Task<BusinessNeedView> Publish(HttpClient client, Guid company, Guid tenant, DateTimeOffset? end = null) {
        var post = await Read<BusinessNeedView>(await client.PostAsJsonAsync(Path(company), new {title="Mua hộp",description="Quy cách",needType="BUY",associationScopeTenantIds=new[]{tenant},expiresAt=end}), HttpStatusCode.Created);
        return await Read<BusinessNeedView>(await client.PostAsJsonAsync($"{Path(company)}/{post.BusinessNeedId}/activate",new {expectedVersion=post.Version}));
    }
    [Fact] public async Task LiveSaControlsDefaultWhileBusinessCanOnlyReadAndMfaIsRequired()
    {
        var clock=new Clock();await using var f=new FoundationFactory(clock,memberBenefits:new Benefits());await f.InitializeAsync();
        var company=Guid.NewGuid();var tenant=Guid.NewGuid();await Seed(f,company,tenant);
        using var sa=Client(f,company,"SUPER_ADMIN");using var owner=Client(f,company);using var aa=Client(f,company,"ASSOCIATION_ADMIN");
        const string config="/api/admin/business-post-policy";
        Assert.Equal(HttpStatusCode.Forbidden,(await owner.PutAsJsonAsync(config,new {defaultLifetimeDays=7,expectedVersion=0})).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await aa.GetAsync(config)).StatusCode);
        await Read<object>(await sa.PutAsJsonAsync(config,new {defaultLifetimeDays=7,expectedVersion=0}));
        Assert.Equal(HttpStatusCode.Conflict,(await sa.PutAsJsonAsync(config,new {defaultLifetimeDays=9,expectedVersion=0})).StatusCode);
        var post=await Publish(owner,company,tenant);Assert.Equal(clock.UtcNow.AddDays(7),post.ExpiresAt);
        Assert.Equal(7,(await Read<Policy>(await owner.GetAsync("/api/b2b/post-display-policy"))).DefaultLifetimeDays);
        f.Iam.MfaVerified=false;Assert.Equal(HttpStatusCode.Forbidden,(await sa.GetAsync(config)).StatusCode);
    }
    [Fact] public async Task EditingKeepsDeadlineWhenOmittedAndExplicitChangeUsesConcurrencyAndOwnership()
    {
        var clock=new Clock();await using var f=new FoundationFactory(clock,memberBenefits:new Benefits());await f.InitializeAsync();
        var company=Guid.NewGuid();var tenant=Guid.NewGuid();await Seed(f,company,tenant);using var owner=Client(f,company);
        var post=await Publish(owner,company,tenant,clock.UtcNow.AddDays(3));var route=$"{Path(company)}/{post.BusinessNeedId}";
        var edited=await Read<BusinessNeedView>(await owner.PutAsJsonAsync(route,new {title="Sửa nội dung",description=post.Description,needType="BUY",associationScopeTenantIds=new[]{tenant},expectedVersion=post.Version}));
        Assert.Equal(post.ExpiresAt,edited.ExpiresAt);
        Assert.Equal(HttpStatusCode.BadRequest,(await owner.PutAsJsonAsync(route+"/display-expiry",new {expectedVersion=edited.Version,expiresAt=clock.UtcNow})).StatusCode);
        var end=clock.UtcNow.AddDays(5);
        var changed=await Read<BusinessNeedView>(await owner.PutAsJsonAsync(route,new {title=edited.Title,description=edited.Description,needType="BUY",associationScopeTenantIds=new[]{tenant},expectedVersion=edited.Version,expiresAt=end}));
        Assert.Equal(end,changed.ExpiresAt);
        Assert.Equal(HttpStatusCode.Conflict,(await owner.PutAsJsonAsync(route+"/display-expiry",new {expectedVersion=edited.Version,expiresAt=end})).StatusCode);
        using var other=Client(f,Guid.NewGuid());Assert.Equal(HttpStatusCode.Forbidden,(await other.PutAsJsonAsync(route+"/display-expiry",new {expectedVersion=changed.Version,expiresAt=end})).StatusCode);
        var renewed=await Read<BusinessNeedView>(await owner.PutAsJsonAsync(route+"/display-expiry",new {expectedVersion=changed.Version,expiresAt=(string?)null}));
        Assert.Equal(clock.UtcNow.AddDays(30),renewed.ExpiresAt);
    }
    [Fact] public async Task ElapsedPostIsHiddenBeforeWorkerAndCloseAndQuotaReleaseAreIdempotent()
    {
        var clock=new Clock();await using var f=new FoundationFactory(clock,verifiedMatching:true,memberBenefits:new Benefits());await f.InitializeAsync();
        var company=Guid.NewGuid();var other=Guid.NewGuid();var tenant=Guid.NewGuid();await Seed(f,company,tenant);await Seed(f,other,tenant);
        using var owner=Client(f,company);using var reader=Client(f,other);
        var post=await Publish(owner,company,tenant,clock.UtcNow.AddHours(1));var route=$"{Path(company)}/{post.BusinessNeedId}";
        Assert.Equal(HttpStatusCode.OK,(await reader.GetAsync($"/api/tenants/{tenant}/b2b/needs/{post.BusinessNeedId}")).StatusCode);
        var paused = await Publish(owner,company,tenant,clock.UtcNow.AddHours(1));
        await Read<BusinessNeedView>(await owner.PostAsJsonAsync($"{Path(company)}/{paused.BusinessNeedId}/pause",new {expectedVersion=paused.Version}));
        clock.UtcNow=clock.UtcNow.AddHours(1);
        Assert.Equal("CLOSED",(await Read<BusinessNeedView>(await owner.GetAsync(route))).Status);
        Assert.Equal(HttpStatusCode.NotFound,(await reader.GetAsync($"/api/tenants/{tenant}/b2b/needs/{post.BusinessNeedId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await owner.PutAsJsonAsync(route+"/display-expiry",new {expectedVersion=post.Version,expiresAt=clock.UtcNow.AddDays(1)})).StatusCode);
        using(var scope=f.Services.CreateScope()) {
            var matching=scope.ServiceProvider.GetRequiredService<MatchingContextBuilder>();
            Assert.Equal(409,(await Assert.ThrowsAsync<RequestFailure>(()=>matching.SystemNeedAsync(post.BusinessNeedId,tenant,null,default))).Status);
            await scope.ServiceProvider.GetRequiredService<B2BLifecycleMaintenance>().RunAsync(default);
        }
        using(var scope=f.Services.CreateScope()) await scope.ServiceProvider.GetRequiredService<B2BLifecycleMaintenance>().RunAsync(default);
        await f.InspectAsync(async db=> {
            Assert.Equal("CLOSED",(await db.BusinessNeeds.SingleAsync(x=>x.BusinessNeedId==post.BusinessNeedId)).Status);
            Assert.Equal("CLOSED",(await db.BusinessNeeds.SingleAsync(x=>x.BusinessNeedId==paused.BusinessNeedId)).Status);
            Assert.Equal(1,await db.Outbox.CountAsync(x=>x.AggregateId==post.BusinessNeedId && x.EventType=="BizConnect.B2BNetworking.BusinessNeedClosed.v1"));
            Assert.Equal(1,await db.Outbox.CountAsync(x=>x.EventType==MemberBenefitReleaseQueue.EventType));
        });
    }
    private sealed class Benefits : BizConnect.B2BNetworking.Application.MembershipBenefits.IMemberBenefitBoundary
    {
        public Task<BizConnect.B2BNetworking.Application.MembershipBenefits.MemberBenefitResult> ConsumeAsync(BizConnect.B2BNetworking.Application.MembershipBenefits.MemberBenefitRequest request,CancellationToken ct) => Task.FromResult(new BizConnect.B2BNetworking.Application.MembershipBenefits.MemberBenefitResult(true,null,0,null,null));
        public Task ReleaseAsync(BizConnect.B2BNetworking.Application.MembershipBenefits.MemberBenefitRequest request,CancellationToken ct) => Task.CompletedTask;
        public Task RegisterExistingAsync(Guid tenant,Guid company,string code,IReadOnlyList<string> references,CancellationToken ct) => Task.CompletedTask;
    }
    private sealed record Policy(int DefaultLifetimeDays);
}
