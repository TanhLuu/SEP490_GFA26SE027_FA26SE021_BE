using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Delivery;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class MembershipReminderTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Configured_scanning_is_tenant_specific_idempotent_and_disabling_stops_queued_delivery()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var db = database.OpenContext();
        var now = new DateTimeOffset(2035, 4, 1, 0, 0, 0, TimeSpan.Zero); var clock = new Clock(now);
        var company = Guid.NewGuid(); var a = Guid.NewGuid(); var b = Guid.NewGuid(); var c = Guid.NewGuid();
        db.Companies.Add(new Company { CompanyId = company, TaxId = "9999700002", LegalName = "Doanh nghiệp kiểm thử nhắc hạn",
            DisplayName = "Doanh nghiệp kiểm thử", Status = CompanyStatus.ACTIVE, CreatedAt = now, UpdatedAt = now });
        foreach (var (tenant, days) in new[] { (a, 20), (b, 1), (c, 5) })
            db.Memberships.Add(new Membership { MembershipId = Guid.NewGuid(), TenantId = tenant, CompanyId = company,
                Status = MembershipStatus.ACTIVE, StartsAt = now.AddDays(-30), EndsAt = now.AddDays(days), ActivatedAt = now.AddDays(-30),
                SourceType = MembershipSourceType.APPLICATION, CreatedAt = now, UpdatedAt = now });
        await db.SaveChangesAsync();
        var service = new MembershipReminderService(new CompanyStore(db), new Actor(), clock, new ActiveTenant());
        var policyA = await service.SaveAsync(a, new([30, 1], 0), default);
        await service.SaveAsync(b, new([], 0), default);
        var scanner = new MembershipRenewalReminderScanner(db, clock);
        Assert.Equal(2, await scanner.ScanAsync(default));
        Assert.Equal(0, await scanner.ScanAsync(default));
        Assert.Equal(2, await db.OutboxMessages.CountAsync(x => x.EventType == MembershipNotifications.RenewalDue));
        await service.SaveAsync(a, new([], policyA.Version), default);
        var sender = new Sender(); var owners = new Owners(company);
        var dispatcher = new MembershipNotificationDispatcher(db, owners, sender, clock);
        while (await dispatcher.DispatchOneAsync(default)) { }
        Assert.Equal(c, Assert.Single(sender.Notices).TenantId);
        Assert.Equal(1, sender.Emails);
        Assert.Equal(1, owners.Lookups); // A was disabled after queueing; B never queued.
    }
    private sealed class Clock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
    private sealed class ActiveTenant : ITargetTenantValidation
    { public Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct) => Task.FromResult(TargetTenantState.ACTIVE); }
    private sealed class Actor : IBusinessActor
    {
        public Guid AccountId { get; } = Guid.NewGuid();
        public Task AssociationAsync(Guid tenantId, CancellationToken ct) => Task.CompletedTask;
        public Task ApplicantAsync(CancellationToken ct) => throw new InvalidOperationException();
        public Task OwnerAsync(Guid companyId, CancellationToken ct) => throw new InvalidOperationException();
        public Task SuperAdminAsync(CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class Owners(Guid company) : ICompanyOwnerLookup
    {
        public int Lookups;
        public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenantId, IReadOnlyList<Guid> companyIds, CancellationToken ct)
        { Lookups++; return Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>([new(company, Guid.NewGuid(), "owner@example.test", "Kiểm thử")]); }
    }
    private sealed class Sender : IMembershipNotificationSender
    {
        public readonly List<InAppNotice> Notices = []; public int Emails;
        public Task SendInAppAsync(InAppNotice notice, CancellationToken ct) { Notices.Add(notice); return Task.CompletedTask; }
        public Task SendRenewalEmailAsync(Guid requestId, CompanyOwnerRecipient owner, string companyName, DateTimeOffset endsAt, CancellationToken ct)
        { Emails++; return Task.CompletedTask; }
    }
}
