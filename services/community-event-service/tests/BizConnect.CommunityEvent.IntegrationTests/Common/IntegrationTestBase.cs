using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.IntegrationTests.Fixtures;
using BizConnect.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests.Common;
[Collection(TestCollection.Name)]
public abstract class IntegrationTestBase : IAsyncLifetime
{
    private readonly PostgreSqlFixture fixture;
    protected IntegrationWebApplicationFactory Factory { get; }
    protected HttpClient Client { get; }
    protected IntegrationTestBase(PostgreSqlFixture fixture)
    { this.fixture = fixture; Factory = new(fixture); Client = Factory.CreateClient(); }
    public async Task InitializeAsync() => await fixture.ResetAsync();
    public async Task DisposeAsync() { Client.Dispose(); await Factory.DisposeAsync(); }
    protected async Task<Guid> TenantAsync()
    {
        var tenant = Guid.NewGuid(); using var scope = Factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<TenantSchemaProvisioner>().EnsureAsync(tenant, CancellationToken.None);
        return tenant;
    }

    protected async Task WithTenantDbAsync(Func<Guid, CommunityEventDbContext, DateTimeOffset, Task> run)
    {
        var tenant = await TenantAsync();
        using var data = TenantData.ForTenant(tenant);
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>();
        await run(tenant, db, Factory.Clock.GetUtcNow());
    }

    protected void Authenticate(Guid tenant, bool owner = false)
    { Factory.Iam.Tenant = tenant; Factory.Iam.Owner = owner; Client.DefaultRequestHeaders.Authorization = new("Bearer", Factory.AccessToken()); }
    protected async Task<Event> SeedEventAsync(Guid tenant, bool paid = false, bool duringEvent = false)
    {
        using var data = TenantData.ForTenant(tenant); using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>(); var now = Factory.Clock.GetUtcNow();
        var e = new Event { VenueName = "Hall", AddressText = "1 Main Street", EventId = Guid.NewGuid(), TenantId = tenant, Title = "Integration event",
            Visibility = ContentVisibility.MEMBERS_ONLY, Status = EventStatus.OPEN, Capacity = 1,
            RegistrationOpensAt = now.AddHours(-1), RegistrationClosesAt = duringEvent ? now.AddMinutes(-2) : now.AddHours(1),
            StartsAt = duringEvent ? now.AddMinutes(-1) : now.AddHours(2), EndsAt = now.AddHours(3),
            PaymentRequired = paid, FeeAmount = paid ? 1000m : null, CreatedByAccountId = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now };
        db.Events.Add(e); await db.SaveChangesAsync(); return e;
    }
    protected async Task<AssociationNotice> SeedNoticeAsync(Guid tenant, int reminders = 0, DateTimeOffset? last = null)
    {
        using var data = TenantData.ForTenant(tenant); using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CommunityEventDbContext>(); var now = Factory.Clock.GetUtcNow();
        var notice = new AssociationNotice { NoticeId = Guid.NewGuid(), TenantId = tenant, Title = "Integration notice", Body = "Body",
            Priority = NoticePriority.NORMAL, AudienceType = NoticeAudienceType.ALL_MEMBERS, Status = NoticeStatus.SENT,
            RecipientCount = 1, ReminderCount = reminders, LastRemindedAt = last, CreatedByAccountId = Guid.NewGuid(),
            CreatedAt = now.AddDays(-4), SentAt = now.AddDays(-3) };
        db.AssociationNotices.Add(notice);
        db.NoticeRecipients.Add(new NoticeRecipient { NoticeId = notice.NoticeId, TenantId = tenant, CompanyId = Factory.Iam.Company,
            AccountId = Factory.Iam.Account, DeliveredAt = now.AddDays(-3) });
        await db.SaveChangesAsync(); return notice;
    }
}
