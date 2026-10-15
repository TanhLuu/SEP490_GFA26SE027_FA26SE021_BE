using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PersistenceTests(PostgreSqlFixture fixture)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Migration_CreatesReconciledSchemaAndRollsBackWithoutModelDrift()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var expected = new[] { "BusinessRegistration", "BusinessRegistrationDocument", "BusinessRegistrationHistory", "Company", "CompanyCapability", "CompanyContact", "CompanyIndustry", "CompanyMarket", "CompanyRepresentative", "CompanyVisibilityPolicy", "InboxMessage", "Industry", "MemberOffer", "Membership", "MembershipApplication", "MembershipChangeRequest", "MembershipContact", "MembershipHistory", "MembershipInvitation", "MembershipPackage", "MembershipPackageVersion", "MembershipPackageSubscription", "OutboxMessage", "ProductService" }.Order().ToArray();
        var actual = await database.StringsAsync("SELECT table_name FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory' ORDER BY table_name");
        Assert.Equal(expected, actual);
        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name IN ('MembershipApplication','MembershipChangeRequest') AND column_name IN ('requested_package_id','approved_package_id')"));
        Assert.All(db.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()), fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Company_ModelA_SizeUniqueAndStaleWritesAreEnforced()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var company = Company();
        var registration = Registration(company);
        db.AddRange(company, registration);
        await db.SaveChangesAsync();
        Assert.Equal(0, company.Version);
        Assert.Null(company.CompanySize);
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM \"Membership\""));
        Assert.Equal("PENDING_VERIFICATION", await database.ScalarAsync<string>("SELECT status FROM \"Company\""));
        var duplicate = Company();
        duplicate.TaxId = company.TaxId;
        db.Add(duplicate);
        await Reject(db.SaveChangesAsync, "23505");
        db.ChangeTracker.Clear();
        await using var first = database.OpenContext();
        await using var stale = database.OpenContext();
        var a = await first.Companies.SingleAsync();
        var b = await stale.Companies.SingleAsync();
        a.CompanySize = new string('a', 100);
        await first.SaveChangesAsync();
        Assert.Equal(1, a.Version);
        Assert.Equal(a.CompanySize, await database.ScalarAsync<string>("SELECT company_size FROM \"Company\""));
        b.DisplayName = "stale";
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync());
        a.CompanySize = null;
        await first.SaveChangesAsync();
        Assert.Equal(2, a.Version);
        Assert.Null((await db.Companies.AsNoTracking().SingleAsync()).CompanySize);
        a.CompanySize = new string('x', 101);
        await Reject(first.SaveChangesAsync, "22001");
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Membership_MultipleTenants_UniquenessAndHistoryProtection()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var company = Company();
        var firstPackage = Package(Guid.NewGuid());
        var secondPackage = Package(Guid.NewGuid());
        var first = Membership(company, firstPackage);
        var second = Membership(company, secondPackage);
        db.AddRange(company, firstPackage, secondPackage, first, second);
        await db.SaveChangesAsync();
        Assert.Equal(2, await db.Memberships.CountAsync());
        first.Status = MembershipStatus.ACTIVE;
        second.Status = MembershipStatus.SUSPENDED;
        await db.SaveChangesAsync();
        Assert.Equal(1, first.Version);
        var duplicate = Membership(company, firstPackage);
        db.Add(duplicate);
        await Reject(db.SaveChangesAsync, "23505");
        db.ChangeTracker.Clear();
        var history = new MembershipHistory { HistoryId=Guid.NewGuid(), MembershipId=first.MembershipId, EventType="FUTURE_EVENT", ToStatus=MembershipStatus.ACTIVE, OccurredAt=Now };
        var offer = new MemberOffer { MemberOfferId=Guid.NewGuid(), MembershipId=first.MembershipId, Title="Informational", Description="No payment", Status=MemberOfferStatus.ACTIVE, CreatedByAccountId=Guid.NewGuid(), CreatedAt=Now, UpdatedAt=Now };
        db.AddRange(history, offer);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear(); // Load only the parent so PostgreSQL, rather than client fixup, proves RESTRICT.
        db.Remove(await db.Memberships.SingleAsync(m => m.MembershipId == first.MembershipId));
        await Reject(db.SaveChangesAsync, "23001", "23503");
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM \"MembershipHistory\""));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM \"MemberOffer\""));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task TenantCatalogs_PackageCodesUniquePerTenant()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var tenant = Guid.NewGuid();
        var other = Guid.NewGuid();
        var company = Company();
        var package = Package(tenant);
        var otherPackage = Package(other);
        db.AddRange(company, package, otherPackage, Membership(company, package));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        db.Add(Package(tenant));
        await Reject(db.SaveChangesAsync, "23505");
        Assert.Equal(2L, await database.ScalarAsync<long>("SELECT count(*) FROM \"MembershipPackage\""));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Application_VersionAndCompanyForeignKeySafety()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var company = Company();
        var application = new MembershipApplication { ApplicationId=Guid.NewGuid(), TenantId=Guid.NewGuid(), CompanyId=company.CompanyId, SubmittedByAccountId=Guid.NewGuid(), Status=MembershipApplicationStatus.DRAFT, CreatedAt=Now, UpdatedAt=Now };
        db.AddRange(company, application); await db.SaveChangesAsync();
        application.Status = MembershipApplicationStatus.SUBMITTED; await db.SaveChangesAsync();
        Assert.Equal(1, application.Version);
        db.ChangeTracker.Clear(); db.Remove(await db.Companies.SingleAsync());
        await Reject(db.SaveChangesAsync, "23001", "23503");
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM \"MembershipApplication\""));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Registration_MetadataHistoryEnumChecksAndIntegrationPayloadRoundTrip()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var company = Company();
        var registration = Registration(company);
        var document = new BusinessRegistrationDocument { DocumentId=Guid.NewGuid(), RegistrationId=registration.RegistrationId, DocumentType="REGISTRATION", FileName="legal.pdf", ObjectKey="documents/legal.pdf", ContentType="application/pdf", ChecksumSha256=new string('a',64), UploadedAt=Now };
        var history = new BusinessRegistrationHistory { HistoryId=Guid.NewGuid(), RegistrationId=registration.RegistrationId, ToStatus=BusinessRegistrationStatus.DRAFT, ChangedByAccountId=Guid.NewGuid(), ChangedAt=Now };
        var inbox = new InboxMessage { EventId=Guid.NewGuid(), EventType="Example", ProducerService="controlled-test", PayloadVersion=1, Payload="{\"test\":true}", OccurredAt=Now, ReceivedAt=Now, Status=InboxStatus.PENDING };
        var outbox = new OutboxMessage { EventId=Guid.NewGuid(), EventType="Example", PayloadVersion=1, Payload="{\"test\":true}", OccurredAt=Now, Status=OutboxStatus.PENDING };
        db.AddRange(company, registration, document, history, inbox, outbox);
        await db.SaveChangesAsync();
        registration.Status=BusinessRegistrationStatus.SUBMITTED;
        await db.SaveChangesAsync();
        Assert.Equal(1, registration.Version);
        Assert.Equal(BusinessRegistrationStatus.SUBMITTED, (await db.BusinessRegistrations.AsNoTracking().SingleAsync()).Status);
        Assert.Contains("\"test\": true", await database.ScalarAsync<string>("SELECT payload::text FROM \"OutboxMessage\""));
        var invalid = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("UPDATE \"Company\" SET status='INVALID'"));
        Assert.Equal("23514", invalid.SqlState);
        invalid = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("UPDATE \"BusinessRegistration\" SET status='0'"));
        Assert.Equal("23514", invalid.SqlState);
        db.ChangeTracker.Clear();
        db.Remove(await db.BusinessRegistrations.SingleAsync());
        await Reject(db.SaveChangesAsync, "23001", "23503");
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM \"BusinessRegistrationDocument\""));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM \"BusinessRegistrationHistory\""));
    }

    private static Company Company() => new() { CompanyId=Guid.NewGuid(), TaxId=Guid.NewGuid().ToString("N"), LegalName="Legal test company", DisplayName="Test company", Status=CompanyStatus.PENDING_VERIFICATION, CreatedAt=Now, UpdatedAt=Now };
    private static BusinessRegistration Registration(Company c) => new() { RegistrationId=Guid.NewGuid(), CompanyId=c.CompanyId, ApplicantAccountId=Guid.NewGuid(), Status=BusinessRegistrationStatus.DRAFT, CreatedAt=Now, UpdatedAt=Now };
    private static MembershipPackage Package(Guid tenant) => new() { PackageId=Guid.NewGuid(), TenantId=tenant, Code="STANDARD", Name="Tenant-owned package", Status=ActiveStatus.ACTIVE, CreatedAt=Now, UpdatedAt=Now };
    private static Membership Membership(Company c, MembershipPackage t) => new() { MembershipId=Guid.NewGuid(), CompanyId=c.CompanyId, TenantId=t.TenantId, PackageId=t.PackageId, SourceType=MembershipSourceType.ADMIN_IMPORT, Status=MembershipStatus.PENDING_FEE, CreatedAt=Now, UpdatedAt=Now };

    private static async Task Reject(Func<CancellationToken, Task<int>> action, params string[] sqlStates)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => action(CancellationToken.None));
        Assert.Contains(Assert.IsType<PostgresException>(exception.InnerException).SqlState, sqlStates);
    }
}
