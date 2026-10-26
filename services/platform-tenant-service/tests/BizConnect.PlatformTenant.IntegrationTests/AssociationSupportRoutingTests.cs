using System.Text.Json;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Application.Tenants;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class AssociationSupportRoutingTests
{
    [PostgreSqlFact]
    public async Task Receiver_scope_workflow_and_notifications_stay_separate_from_platform_support()
    {
        using var isolated = new PostgreSqlTestDatabase(createFromModel: true);
        await using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>().UseNpgsql(isolated.ConnectionString).Options);
        var now = DateTimeOffset.UtcNow;
        var receiver = Guid.NewGuid(); var foreign = Guid.NewGuid(); var company = Guid.NewGuid(); var owner = Guid.NewGuid();
        foreach (var id in new[]{receiver,foreign})
        {
            var tenant = Tenant.CreatePending(id, "T"+id.ToString("N"), "Association", owner, now);
            db.Tenants.Add(tenant); db.Entry(tenant).Property(x=>x.Status).CurrentValue=TenantStatus.ACTIVE;
            db.TenantProfiles.Add(TenantProfile.CreateInitial(id, "Association "+id.ToString("N"), null, null, null, null, now));
        }
        await db.SaveChangesAsync();
        var repository = new SupportRepository(db, NullLogger<SupportRepository>.Instance);
        var inbox = new AssociationSupportInbox(db); var conversation = new SupportConversationRepository(db);
        var request = await repository.CreateForCompanyAsync(company,owner,new("MEMBERSHIP_BENEFIT","Question","Details",receiver),now,default);
        Assert.Null(await repository.GetByIdAsync(request.SupportRequestId,default));
        Assert.Null(await repository.GetTenantRequestAsync(receiver,request.SupportRequestId,default));
        Assert.Null(await inbox.GetAsync(foreign,request.SupportRequestId,default));
        Assert.NotNull(await inbox.GetAsync(receiver,request.SupportRequestId,default));
        var lists = new PlatformListQueries(db);
        Assert.Empty((await lists.GetSupportRequestsAsync(null,1,20,default)).Items);
        Assert.Single((await inbox.ListAsync(receiver,1,20,default)).Items);
        Assert.Empty((await inbox.ListAsync(foreign,1,20,default)).Items);
        var companyTicket = Assert.Single((await lists.GetCompanySupportRequestsAsync(company,1,20,default)).Items);
        Assert.Equal(receiver, companyTicket.RecipientTenantId); Assert.StartsWith("Association ", companyTicket.RecipientName);
        Assert.Equal(receiver, Assert.Single(await inbox.RecipientsAsync(new HashSet<Guid>{receiver},default)).TenantId);
        Assert.Empty((await lists.GetCompanySupportRequestsAsync(Guid.NewGuid(),1,20,default)).Items);
        await Assert.ThrowsAsync<NotFoundException>(()=>conversation.StartAsync(request.SupportRequestId,Guid.NewGuid(),now,default));
        var admin = new Actor(receiver);
        var service = new AssociationSupportService(inbox,conversation,new TenantAccessAuthorizer(admin),admin,TimeProvider.System);
        await Assert.ThrowsAsync<ForbiddenException>(()=>service.GetAsync(foreign,request.SupportRequestId,default));
        await Assert.ThrowsAsync<NotFoundException>(()=>service.GetAsync(receiver,Guid.NewGuid(),default));
        var started = await service.ApplyAsync(receiver,request.SupportRequestId,"START",new(Guid.NewGuid(),request.Version,"Accepted"),default);
        var resolved = await service.ApplyAsync(receiver,request.SupportRequestId,"RESOLVE",new(Guid.NewGuid(),started.Version,"Result"),default);
        Assert.Equal(SupportRequestStatus.RESOLVED,resolved.Status);
        await Assert.ThrowsAsync<ApplicationValidationException>(()=>service.ApplyAsync(receiver,request.SupportRequestId,"CONFIRM",new(Guid.NewGuid(),resolved.Version,"Confirm"),default));
        var confirmed = await conversation.ApplyAsync(null,request.SupportRequestId,owner,"BUSINESS","CONFIRM",new(Guid.NewGuid(),resolved.Version,"Confirmed"),now.AddMinutes(1),default);
        Assert.Equal(SupportRequestStatus.CLOSED,confirmed.Status); Assert.Equal("BUSINESS_CONFIRMED",confirmed.ClosureReason);
        var notices=await db.OutboxMessages.Where(x=>x.AggregateId==request.SupportRequestId).OrderBy(x=>x.OccurredAt).ToArrayAsync();
        var facts=notices.Select(x=>JsonDocument.Parse(x.Payload)).ToArray();
        try
        {
            Assert.Contains(facts,x=>x.RootElement.GetProperty("Side").GetString()=="AA_RECEIVER");
            Assert.Contains(facts,x=>x.RootElement.GetProperty("Side").GetString()=="BUSINESS");
            Assert.All(facts,x=>Assert.Equal(receiver,x.RootElement.GetProperty("RecipientTenantId").GetGuid()));
            Assert.DoesNotContain(facts,x=>x.RootElement.GetProperty("Side").GetString()=="SA");
        }
        finally { foreach(var fact in facts) fact.Dispose(); }
    }
    private sealed class Actor(Guid tenant) : ICurrentAccount
    {
        public bool IsAuthenticated=>true; public Guid? AccountId{get;}=Guid.NewGuid(); public Guid? TenantId=>tenant;
        public IReadOnlyCollection<string> Roles=>["ASSOCIATION_ADMIN"]; public IReadOnlyCollection<string> Permissions=>[TenantPermissions.SupportRead,TenantPermissions.SupportCreate];
        public bool IsSuperAdmin=>false; public bool HasPermission(string permission)=>Permissions.Contains(permission);
    }
}
