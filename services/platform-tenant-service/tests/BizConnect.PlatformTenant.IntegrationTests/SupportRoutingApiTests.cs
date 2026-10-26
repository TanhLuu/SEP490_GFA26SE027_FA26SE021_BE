using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class SupportRoutingApiTests
{
    [PostgreSqlFact]
    public async Task Three_channels_reject_wrong_responsibility_and_open_only_the_receivers_workspace()
    {
        var tenant = Guid.NewGuid(); var foreign = Guid.NewGuid(); var company = Guid.NewGuid(); var member = Guid.NewGuid(); var owner = Guid.NewGuid();
        await using var factory = new PlatformTenantWebApplicationFactory(true)
        {
            ConfigureIntegration = builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<ICompanySupportRelations>(); services.AddSingleton<ICompanySupportRelations>(new Relations(tenant));
                services.RemoveAll<ISupportTargetReader>(); services.AddSingleton<ISupportTargetReader>(new Targets(member, company, tenant));
            })
        };
        using var sa = factory.CreateAuthenticatedClient(superAdmin: true);
        using var business = factory.CreateAuthenticatedClient(accountId: owner, tenantId: company, role: "BUSINESS_OWNER");
        using var aa = factory.CreateAuthenticatedClient(tenantId: tenant, role: "ASSOCIATION_ADMIN");
        using var otherAA = factory.CreateAuthenticatedClient(tenantId: foreign, role: "ASSOCIATION_ADMIN");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
            foreach (var id in new[] { tenant, foreign })
            {
                var entity = Tenant.CreatePending(id, "T" + id.ToString("N"), "Association", owner, factory.Clock.GetUtcNow());
                db.Tenants.Add(entity); db.Entry(entity).Property(x => x.Status).CurrentValue = TenantStatus.ACTIVE;
                db.TenantProfiles.Add(TenantProfile.CreateInitial(id, "Association", null, null, null, null, factory.Clock.GetUtcNow()));
            }
            await db.SaveChangesAsync();
        }
        var companyPath = $"/api/companies/{company}/support-requests";
        var tenantPath = $"/api/tenants/{tenant}/support-requests";
        Assert.Equal(HttpStatusCode.BadRequest, (await business.PostAsJsonAsync(companyPath, new { category = "MEMBERSHIP_RENEWAL", subject = "Wrong", description = "Details" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await business.PostAsJsonAsync(companyPath, new { category = "ACCOUNT_ACCESS", recipientTenantId = tenant, subject = "Wrong", description = "Details" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await aa.PostAsJsonAsync(tenantPath, new { category = "MEMBERSHIP_RENEWAL", subject = "Wrong", description = "Details" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await business.PostAsJsonAsync(companyPath, new { category = "Tự nhập", subject = "Wrong", description = "Details" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await business.PostAsJsonAsync(companyPath, new { category = "MEMBERSHIP_RENEWAL", recipientTenantId = foreign, subject = "Wrong", description = "Details" })).StatusCode);

        var aaCreated = await aa.PostAsJsonAsync(tenantPath, new { category = "ASSOCIATION_PROFILE", subject = "Association profile", description = "Details" });
        Assert.Equal(HttpStatusCode.Created, aaCreated.StatusCode);
        var aaTicket = await aaCreated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AA_TO_SA", aaTicket.GetProperty("channel").GetString());
        var aaId = aaTicket.GetProperty("supportRequestId").GetGuid();
        var aaContext = await sa.GetFromJsonAsync<JsonElement>($"/api/admin/support-requests/{aaId}/context");
        Assert.Equal("ADMIN_TENANT", aaContext.GetProperty("actions")[0].GetProperty("code").GetString());

        var platformCreated = await business.PostAsJsonAsync(companyPath, new { category = "ACCOUNT_ACCESS", subject = "Account issue", description = "Details" });
        Assert.Equal(HttpStatusCode.Created, platformCreated.StatusCode);
        var platformTicket = await platformCreated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("BUSINESS_TO_SA", platformTicket.GetProperty("channel").GetString());
        Assert.Equal(owner, platformTicket.GetProperty("relatedObjectId").GetGuid());
        var platformId = platformTicket.GetProperty("supportRequestId").GetGuid();
        var platformContext = await sa.GetFromJsonAsync<JsonElement>($"/api/admin/support-requests/{platformId}/context");
        Assert.Equal("ADMIN_ACCOUNT", platformContext.GetProperty("actions")[0].GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await aa.GetAsync($"/api/tenants/{tenant}/support-inbox/{platformId}/context")).StatusCode);

        var receivedCreated = await business.PostAsJsonAsync(companyPath, new { category = "MEMBERSHIP_RENEWAL", recipientTenantId = tenant, relatedObjectId = member, subject = "Renewal issue", description = "Details" });
        Assert.Equal(HttpStatusCode.Created, receivedCreated.StatusCode);
        var received = await receivedCreated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("BUSINESS_TO_AA", received.GetProperty("channel").GetString());
        var receivedId = received.GetProperty("supportRequestId").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await sa.GetAsync($"/api/admin/support-requests/{receivedId}/context")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otherAA.GetAsync($"/api/tenants/{foreign}/support-inbox/{receivedId}/context")).StatusCode);
        var context = await aa.GetFromJsonAsync<JsonElement>($"/api/tenants/{tenant}/support-inbox/{receivedId}/context");
        Assert.Equal("ASSOCIATION_MEMBERSHIP", context.GetProperty("actions")[0].GetProperty("code").GetString());
        factory.RevokeClient(aa);
        Assert.Equal(HttpStatusCode.Unauthorized, (await aa.GetAsync($"/api/tenants/{tenant}/support-inbox/{receivedId}/context")).StatusCode);

        var filtered = await sa.GetFromJsonAsync<JsonElement>("/api/admin/support-requests/page?category=ACCOUNT_ACCESS&channel=BUSINESS_TO_SA&search=Account");
        Assert.Equal(1, filtered.GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await sa.GetAsync("/api/admin/support-requests/page?category=MEMBERSHIP_RENEWAL")).StatusCode);
    }
    private sealed class Relations(Guid tenant) : ICompanySupportRelations
    { public Task<IReadOnlySet<Guid>> TenantIdsAsync(Guid companyId, CancellationToken ct) => Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid> { tenant }); }
    private sealed class Targets(Guid member, Guid company, Guid tenant) : ISupportTargetReader
    {
        public Task<SupportTargetPage> ListAsync(SupportTargetScope scope, int page, CancellationToken ct) => Task.FromResult(new SupportTargetPage([new(member, "Member")], page, false));
        public Task EnsureAsync(SupportTargetScope scope, Guid id, bool receiver, CancellationToken ct)
        {
            if (id != member || scope.CompanyId != company || scope.RecipientTenantId != tenant || scope.Category != SupportCategory.MEMBERSHIP_RENEWAL)
                throw new ForbiddenException("Unrelated member");
            return Task.CompletedTask;
        }
    }
}
