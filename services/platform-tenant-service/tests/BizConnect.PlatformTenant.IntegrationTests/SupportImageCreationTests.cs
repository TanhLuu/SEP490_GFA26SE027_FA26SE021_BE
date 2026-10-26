using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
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
public sealed class SupportImageCreationTests
{
    private static readonly byte[] Png = [137,80,78,71,13,10,26,10,0,0,0,0];
    private static MultipartFormDataContent Form(int count = 1, byte[]? bytes = null, string type = "image/png", Guid? recipient = null)
    {
        var form = new MultipartFormDataContent {
            {new StringContent("Question with image"), "subject"},
            {new StringContent("Description"), "description"}
        };
        if (recipient is { } id) form.Add(new StringContent(id.ToString()), "recipientTenantId");
        for (var i=0;i<count;i++) {
            var file = new ByteArrayContent(bytes ?? Png); file.Headers.ContentType = new MediaTypeHeaderValue(type);
            form.Add(file, "files", "evidence"+i+".png");
        }
        return form;
    }

    [PostgreSqlFact]
    public async Task Creation_attaches_images_to_initial_message_for_all_three_channels_and_keeps_them_private()
    {
        var tenant=Guid.NewGuid(); var company=Guid.NewGuid(); var actor=Guid.NewGuid();
        await using var factory=new PlatformTenantWebApplicationFactory(true) {
            ConfigureIntegration=builder=>builder.ConfigureServices(services=> {
                services.RemoveAll<ICompanySupportRelations>(); services.AddSingleton<ICompanySupportRelations>(new Relations(tenant));
            })
        };
        using var sa=factory.CreateAuthenticatedClient(superAdmin:true);
        using var business=factory.CreateAuthenticatedClient(accountId:actor,tenantId:company,role:"BUSINESS_OWNER");
        using var aa=factory.CreateAuthenticatedClient(tenantId:tenant,role:"ASSOCIATION_ADMIN");
        using var stranger=factory.CreateAuthenticatedClient(tenantId:Guid.NewGuid(),role:"BUSINESS_OWNER");
        await using(var scope=factory.Services.CreateAsyncScope()) {
            var db=scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            var row=Tenant.CreatePending(tenant,"T"+tenant.ToString("N"),"Association",actor,factory.Clock.GetUtcNow());
            db.Tenants.Add(row); db.Entry(row).Property(t=>t.Status).CurrentValue=TenantStatus.ACTIVE;
            db.TenantProfiles.Add(TenantProfile.CreateInitial(tenant,"Association",null,null,null,null,factory.Clock.GetUtcNow()));
            await db.SaveChangesAsync();
        }
        foreach(var channel in new[]{"BUSINESS_TO_SA","BUSINESS_TO_AA","AA_TO_SA"}) {
            var sender=channel=="AA_TO_SA" ? aa : business;
            var path=channel=="AA_TO_SA" ? $"/api/tenants/{tenant}/support-requests" : $"/api/companies/{company}/support-requests";
            using var form=Form(count:3,recipient:channel=="BUSINESS_TO_AA" ? tenant : null);
            using var response=await sender.PostAsync(path+"/with-files",form);
            Assert.Equal(HttpStatusCode.Created,response.StatusCode);
            var body=await response.Content.ReadFromJsonAsync<JsonElement>();
            var id=body.GetProperty("supportRequestId").GetGuid();
            Assert.Equal("OPEN",body.GetProperty("status").GetString());
            var messages=await sender.GetFromJsonAsync<SupportMessagePage>($"{path}/{id}/messages");
            var message=Assert.Single(messages!.Items);
            Assert.Equal("CREATED",message.Kind); Assert.Equal(3,message.Attachments.Count);
            var receiver=channel=="BUSINESS_TO_AA" ? aa : sa;
            var receiverBase=channel=="BUSINESS_TO_AA" ? $"/api/tenants/{tenant}/support-inbox/{id}" : $"/api/admin/support-requests/{id}";
            foreach(var file in message.Attachments) {
                var download=$"{receiverBase}/attachments/{file.AttachmentId}/download";
                using var received=await receiver.GetAsync(download);
                Assert.Equal(HttpStatusCode.OK,received.StatusCode);
                Assert.Equal(Png,await received.Content.ReadAsByteArrayAsync());
                Assert.Equal("image/png",received.Content.Headers.ContentType!.MediaType);
                Assert.Equal("attachment",received.Content.Headers.ContentDisposition!.DispositionType);
                Assert.Equal(HttpStatusCode.Forbidden,(await stranger.GetAsync($"/api/companies/{company}/support-requests/{id}/attachments/{file.AttachmentId}/download")).StatusCode);
                if(channel=="BUSINESS_TO_AA") Assert.Equal(HttpStatusCode.NotFound,(await sa.GetAsync($"/api/admin/support-requests/{id}/attachments/{file.AttachmentId}/download")).StatusCode);
            }
        }
    }

    [PostgreSqlFact]
    public async Task Invalid_images_are_rejected_without_creating_requests_or_orphan_attachments()
    {
        await using var factory=new PlatformTenantWebApplicationFactory(true);
        var company=Guid.NewGuid();
        using var client=factory.CreateAuthenticatedClient(tenantId:company,role:"BUSINESS_OWNER");
        var path=$"/api/companies/{company}/support-requests/with-files";
        foreach(var invalid in new[]{Form(4),Form(bytes:new byte[SupportFiles.MaxBytes+1]),
            Form(bytes:Encoding.UTF8.GetBytes("%PDF-1.7 fake file"),type:"application/pdf"),
            Form(bytes:Encoding.UTF8.GetBytes("%PDF-1.7 fake file"),type:"image/png")}) {
            using(invalid) Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsync(path,invalid)).StatusCode);
        }
        await using var scope=factory.Services.CreateAsyncScope();
        var db=scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        Assert.False(await db.SupportRequests.AnyAsync(r=>r.RequesterCompanyId==company));
        Assert.False(await db.SupportAttachments.AnyAsync());
    }
    private sealed class Relations(Guid tenant):ICompanySupportRelations {
        public Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid companyId,CancellationToken ct)=>Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>{tenant});
    }
}
