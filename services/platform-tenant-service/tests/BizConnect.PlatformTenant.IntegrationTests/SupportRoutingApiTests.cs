using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class SupportRoutingApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static async Task<SupportRequestResponse> Ticket(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SupportRequestResponse>(Json))!;
    }

    [PostgreSqlFact]
    public async Task Three_roles_use_recipient_only_and_private_conversations_remain_isolated()
    {
        var tenant=Guid.NewGuid(); var foreign=Guid.NewGuid(); var company=Guid.NewGuid(); var owner=Guid.NewGuid();
        await using var factory=new PlatformTenantWebApplicationFactory(true) {
            ConfigureIntegration=builder=>builder.ConfigureServices(services=> {
                services.RemoveAll<ICompanySupportRelations>(); services.AddSingleton<ICompanySupportRelations>(new Relations(tenant));
            })
        };
        using var sa=factory.CreateAuthenticatedClient(superAdmin:true);
        using var business=factory.CreateAuthenticatedClient(accountId:owner,tenantId:company,role:"BUSINESS_OWNER");
        using var aa=factory.CreateAuthenticatedClient(tenantId:tenant,role:"ASSOCIATION_ADMIN");
        using var otherAA=factory.CreateAuthenticatedClient(tenantId:foreign,role:"ASSOCIATION_ADMIN");
        using var otherBusiness=factory.CreateAuthenticatedClient(tenantId:Guid.NewGuid(),role:"BUSINESS_OWNER");
        using var staff=factory.CreateAuthenticatedClient(tenantId:tenant,role:"CUSTOM",permissions:["TENANT_SUPPORT_READ","TENANT_SUPPORT_CREATE"]);
        await using(var scope=factory.Services.CreateAsyncScope()) {
            var db=scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            foreach(var id in new[]{tenant,foreign}) {
                var row=Tenant.CreatePending(id,"T"+id.ToString("N"),"Association",owner,factory.Clock.GetUtcNow());
                db.Tenants.Add(row); db.Entry(row).Property(x=>x.Status).CurrentValue=TenantStatus.ACTIVE;
                db.TenantProfiles.Add(TenantProfile.CreateInitial(id,"Association",null,null,null,null,factory.Clock.GetUtcNow()));
            }
            await db.SaveChangesAsync();
        }
        var companyPath=$"/api/companies/{company}/support-requests";
        var tenantPath=$"/api/tenants/{tenant}/support-requests";
        Assert.Equal(HttpStatusCode.Forbidden,(await business.PostAsJsonAsync(companyPath,new {subject="Wrong recipient",description="Details",recipientTenantId=foreign})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await aa.PostAsJsonAsync(tenantPath,new {subject="Wrong recipient",description="Details",recipientTenantId=tenant})).StatusCode);
        var associationTicket=await Ticket(await business.PostAsJsonAsync(companyPath,new {subject="Association question",description="Details",recipientTenantId=tenant}),HttpStatusCode.Created);
        Assert.Equal(SupportChannel.BUSINESS_TO_AA,associationTicket.Channel);
        var inbox=$"/api/tenants/{tenant}/support-inbox/{associationTicket.SupportRequestId}";
        Assert.Equal(HttpStatusCode.NotFound,(await sa.GetAsync($"/api/admin/support-requests/{associationTicket.SupportRequestId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await otherAA.GetAsync($"/api/tenants/{foreign}/support-inbox/{associationTicket.SupportRequestId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await staff.GetAsync(inbox)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await otherBusiness.GetAsync($"{companyPath}/{associationTicket.SupportRequestId}")).StatusCode);
        var accepted=await Ticket(await aa.PostAsJsonAsync(inbox+"/messages",new SupportReplyInput(Guid.NewGuid(),associationTicket.Version,"Please describe the problem.")));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS,accepted.Status);
        var result=await Ticket(await aa.PostAsJsonAsync(inbox+"/resolve",new SupportReplyInput(Guid.NewGuid(),accepted.Version,"The problem is fixed.")));
        Assert.Equal(SupportRequestStatus.RESOLVED,result.Status);
        var sender=$"{companyPath}/{associationTicket.SupportRequestId}";
        Assert.Equal(HttpStatusCode.Conflict,(await business.PostAsJsonAsync(sender+"/messages",new SupportReplyInput(Guid.NewGuid(),result.Version,"Ordinary reply"))).StatusCode);
        factory.Clock.SetUtcNow(factory.Clock.GetUtcNow().AddDays(30));
        var key=Guid.NewGuid(); var reopen=new SupportReplyInput(key,result.Version,"I still need help.");
        var reopened=await Ticket(await business.PostAsJsonAsync(sender+"/reopen",reopen));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS,reopened.Status);
        Assert.Equal(reopened.Version,(await Ticket(await business.PostAsJsonAsync(sender+"/reopen",reopen))).Version);
        Assert.Equal(HttpStatusCode.Conflict,(await business.PostAsJsonAsync(sender+"/reopen",reopen with {Body="Changed content"})).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await aa.PostAsJsonAsync(inbox+"/resolve",new SupportReplyInput(Guid.NewGuid(),result.Version,"Stale result"))).StatusCode);
        var platform=await Ticket(await business.PostAsJsonAsync(companyPath,new {subject="Platform question",description="Details"}),HttpStatusCode.Created);
        Assert.Equal(SupportChannel.BUSINESS_TO_SA,platform.Channel);
        Assert.Equal(HttpStatusCode.NotFound,(await aa.GetAsync($"/api/tenants/{tenant}/support-inbox/{platform.SupportRequestId}")).StatusCode);
        var toSA=await Ticket(await aa.PostAsJsonAsync(tenantPath,new {subject="Association platform question",description="Details"}),HttpStatusCode.Created);
        Assert.Equal(SupportChannel.AA_TO_SA,toSA.Channel);
        var admin=$"/api/admin/support-requests/{toSA.SupportRequestId}";
        var processing=await Ticket(await sa.PostAsJsonAsync(admin+"/messages",new SupportReplyInput(Guid.NewGuid(),toSA.Version,"Investigating.")));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS,processing.Status);
        var solved=await Ticket(await sa.PostAsJsonAsync(admin+"/resolve",new SupportReplyInput(Guid.NewGuid(),processing.Version,"Fixed configuration.")));
        Assert.Equal(SupportRequestStatus.RESOLVED,solved.Status);
        Assert.Equal(SupportRequestStatus.IN_PROGRESS,(await Ticket(await aa.PostAsJsonAsync($"{tenantPath}/{toSA.SupportRequestId}/reopen",new SupportReplyInput(Guid.NewGuid(),solved.Version,"Still seeing the issue.")))).Status);
        foreach(var path in new[]{companyPath+"/options",companyPath+"/targets",admin+"/context"})
            Assert.Equal(HttpStatusCode.NotFound,(await sa.GetAsync(path)).StatusCode);
        foreach(var action in new[]{"start","request-info","confirm","cancel","access-grants"})
            Assert.Equal(HttpStatusCode.NotFound,(await sa.PostAsJsonAsync(admin+"/"+action,new {})).StatusCode);
        var queue=await sa.GetFromJsonAsync<JsonElement>("/api/admin/support-requests/page?search=Platform&channel=BUSINESS_TO_SA");
        Assert.Equal(1,queue.GetProperty("totalCount").GetInt32());
        Assert.False(queue.GetProperty("items")[0].TryGetProperty("category",out _));
        factory.RevokeClient(aa);
        Assert.Equal(HttpStatusCode.Unauthorized,(await aa.GetAsync(inbox)).StatusCode);
    }
    private sealed class Relations(Guid tenant):ICompanySupportRelations {
        public Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid companyId,CancellationToken ct)=>Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>{tenant});
    }
}
