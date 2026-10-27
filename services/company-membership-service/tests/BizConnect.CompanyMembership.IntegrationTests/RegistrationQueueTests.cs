using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.CompanyMembership.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

public sealed class RegistrationQueueTests
{
    [LocalPostgresFact]
    public async Task PendingQueueFiltersBeforeCountingAndPagingAndRemovesApprovedRegistrations()
    {
        var config = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("BIZCONNECT_LOCAL_PACKAGE_TEST_CONNECTION"));
        if (config.Host is not ("localhost" or "127.0.0.1") || (config.Port != 5432 && !(Environment.GetEnvironmentVariable("BIZCONNECT_TEST_ISOLATED") == "true" && config.Username == "company_test_user"))
            || config.Database != "company_membership_db" || config.SearchPath != "public")
            throw new InvalidOperationException("Only the existing local Company database is allowed for rollback tests.");
        config.IncludeErrorDetail = false;
        await using var db = new CompanyMembershipDbContext(new DbContextOptionsBuilder<CompanyMembershipDbContext>().UseNpgsql(config.ConnectionString).Options);
        var prefix = "RegistrationQueue_" + Guid.NewGuid().ToString("N");
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'");
            var now = DateTimeOffset.UtcNow;
            var expected = new List<Guid>();
            BusinessRegistration? toApprove = null;
            foreach (var status in Enum.GetValues<BusinessRegistrationStatus>())
            {
                string tax;
                do { tax = Random.Shared.NextInt64(1000000000, 10000000000).ToString(System.Globalization.CultureInfo.InvariantCulture); }
                while (await db.Companies.AnyAsync(x => x.TaxId == tax));
                var company = new Company
                {
                    CompanyId = Guid.NewGuid(), TaxId = tax, LegalName = prefix + status, DisplayName = prefix + status,
                    Status = status == BusinessRegistrationStatus.APPROVED ? CompanyStatus.ACTIVE : CompanyStatus.PENDING_VERIFICATION,
                    VerifiedAt = status == BusinessRegistrationStatus.APPROVED ? now : null, CreatedAt = now, UpdatedAt = now,
                };
                var registration = new BusinessRegistration
                {
                    RegistrationId = Guid.NewGuid(), ApplicantAccountId = Guid.NewGuid(), CompanyId = company.CompanyId,
                    Status = status, CreatedAt = now, UpdatedAt = now,
                };
                db.AddRange(company, registration);
                if (status is BusinessRegistrationStatus.SUBMITTED or BusinessRegistrationStatus.UNDER_REVIEW or BusinessRegistrationStatus.NEED_MORE_INFO)
                    expected.Add(registration.RegistrationId);
                if (status == BusinessRegistrationStatus.UNDER_REVIEW) toApprove = registration;
            }
            await db.SaveChangesAsync();
            var store = new CompanyStore(db);
            var queue = await store.RegistrationsAsync(null, prefix, 1, 20, default);
            Assert.Equal(3, queue.Total);
            Assert.Equal(expected.Order(), queue.Items.Select(x => x.RegistrationId).Order());
            var pages = new List<Guid>();
            for (var page = 1; page <= 3; page++)
            {
                var result = await store.RegistrationsAsync(null, prefix, page, 1, default);
                Assert.Equal(3, result.Total);
                pages.Add(Assert.Single(result.Items).RegistrationId);
            }
            Assert.Equal(expected.Order(), pages.Order());
            Assert.Empty((await store.RegistrationsAsync(null, prefix, 4, 1, default)).Items);
            foreach (var status in new[] { BusinessRegistrationStatus.SUBMITTED, BusinessRegistrationStatus.UNDER_REVIEW, BusinessRegistrationStatus.NEED_MORE_INFO })
                Assert.Equal(status, Assert.Single((await store.RegistrationsAsync(status, prefix, 1, 20, default)).Items).Status);
            Assert.Single((await store.RegistrationsAsync(BusinessRegistrationStatus.APPROVED, prefix, 1, 20, default)).Items);

            toApprove!.Status = BusinessRegistrationStatus.APPROVED;
            var approvedCompany = await db.Companies.SingleAsync(x => x.CompanyId == toApprove.CompanyId);
            approvedCompany.Status = CompanyStatus.ACTIVE;
            approvedCompany.VerifiedAt = now;
            await db.SaveChangesAsync();
            queue = await store.RegistrationsAsync(null, prefix, 1, 20, default);
            Assert.Equal(2, queue.Total);
            Assert.DoesNotContain(queue.Items, x => x.RegistrationId == toApprove.RegistrationId);
            Assert.Equal(2, (await store.VerifiedCompaniesAsync(null, prefix, 1, 20, default)).Total);
            await transaction.RollbackAsync();
        }
        Assert.False(await db.Companies.AsNoTracking().AnyAsync(x => x.LegalName.StartsWith(prefix)));
    }
}
