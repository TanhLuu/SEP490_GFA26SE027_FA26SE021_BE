using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class ScheduledPackageTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Paid_next_term_preserves_current_package_until_start_and_advances_once_in_postgres()
    {
        // The fixture owns a disposable cm_test_* database. No Development host,
        // user-secrets, dev schema or external payment service is used.
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var now = new DateTimeOffset(2035, 3, 1, 0, 0, 0, TimeSpan.Zero);
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid(); var memberId = Guid.NewGuid();
        var first = Package(tenant, "CURRENT", now); var second = Package(tenant, "NEXT", now);
        var offer = new MembershipPackageVersion { PackageVersionId = Guid.NewGuid(), PackageId = second.PackageId,
            Version = 1, Name = "Gói kỳ sau", Price = 150000, BillingCycle = "MONTHLY", CreatedAt = now };
        second.CurrentVersionId = offer.PackageVersionId;
        second.CurrentVersion = 1;
        var starts = now.AddDays(10); var ends = starts.AddMonths(1); var currentInvoice = Guid.NewGuid();
        var member = new Membership { MembershipId = memberId, TenantId = tenant, CompanyId = company,
            PackageId = first.PackageId, Status = MembershipStatus.ACTIVE, SourceType = MembershipSourceType.ADMIN_IMPORT,
            StartsAt = now.AddDays(-10), EndsAt = ends, BillingInvoiceId = currentInvoice,
            ActivatedAt = now.AddDays(-10), CreatedAt = now, UpdatedAt = now };
        var term = new MembershipPackageSubscription { SubscriptionId = Guid.NewGuid(), MembershipId = memberId,
            PackageVersionId = offer.PackageVersionId, ClientRequestId = Guid.NewGuid(), BillingInvoiceId = Guid.NewGuid(),
            Status = PackageSubscriptionStatus.PAID, StartsAt = starts, EndsAt = ends, DueAt = now.AddDays(7), CreatedAt = now };
        db.AddRange(new Company { CompanyId = company, TaxId = "9999700001", LegalName = "Doanh nghiệp test",
            DisplayName = "Doanh nghiệp test", Status = CompanyStatus.ACTIVE, CreatedAt = now, UpdatedAt = now },
            first, second, offer, member, term);
        await db.SaveChangesAsync();
        var clock = new Clock(now);
        var service = new BillingInvoiceStatusHandler(new CompanyStore(db), clock, new NoPaymentCalls());
        Assert.False(await service.AdvanceScheduledAsync(memberId, tenant, default));
        Assert.Equal(first.PackageId, member.PackageId);
        clock.Now = starts;
        Assert.True(await service.AdvanceScheduledAsync(memberId, tenant, default));
        db.ChangeTracker.Clear();
        var saved = await db.Memberships.SingleAsync(x => x.MembershipId == memberId);
        Assert.Equal(second.PackageId, saved.PackageId); Assert.Equal(term.BillingInvoiceId, saved.BillingInvoiceId);
        Assert.Equal(ends, saved.EndsAt);
        Assert.False(await service.AdvanceScheduledAsync(memberId, tenant, default));
        Assert.Equal(1, await db.MembershipHistories.CountAsync(x => x.MembershipId == memberId && x.EventType == "PACKAGE_TERM_STARTED"));
        Assert.Equal(1, await db.OutboxMessages.CountAsync(x => x.AggregateId == memberId && x.EventType == "company.membership.activated.v1"));
    }

    private static MembershipPackage Package(Guid tenant, string code, DateTimeOffset now) => new()
    {
        PackageId = Guid.NewGuid(), TenantId = tenant, Code = code, Name = code, Status = ActiveStatus.ACTIVE,
        Price = 150000, BillingCycle = "MONTHLY", CreatedAt = now, UpdatedAt = now
    };
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    { public DateTimeOffset Now = now; public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class NoPaymentCalls : IBillingMembershipFeeClient
    {
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct) => throw new NotSupportedException();
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid sourceId, CancellationToken ct) => throw new NotSupportedException();
        public Task CancelAsync(Guid tenantId, Guid sourceId, Guid companyId, string reason, CancellationToken ct) => throw new NotSupportedException();
    }
}
