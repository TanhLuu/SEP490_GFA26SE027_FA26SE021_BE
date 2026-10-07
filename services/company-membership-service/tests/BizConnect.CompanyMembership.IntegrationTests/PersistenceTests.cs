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
        var expected = new[] { "BusinessRegistration", "BusinessRegistrationDocument", "BusinessRegistrationHistory", "Company", "CompanyCapability", "CompanyContact", "CompanyIndustry", "CompanyMarket", "CompanyRepresentative", "CompanyVisibilityPolicy", "InboxMessage", "Industry", "MemberOffer", "Membership", "MembershipApplication", "MembershipApplicationDocument", "MembershipApplicationRequirement", "MembershipChangeRequest", "MembershipContact", "MembershipHistory", "MembershipInformationRequest", "MembershipInvitation", "MembershipRequirement", "MembershipTag", "MembershipTagAssignment", "MembershipTier", "MembershipTierBenefit", "OrganizationUnit", "OrganizationUnitMembership", "OrganizationUnitType", "OutboxMessage", "ProductService" };
        var actual = await database.StringsAsync("""
            SELECT table_name FROM information_schema.tables
            WHERE table_schema='public' AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory'
            ORDER BY table_name
            """);
        Assert.Equal(expected, actual);
        Assert.Equal(3, (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.Equal(3, db.Database.GetMigrations().Count());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(281L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name<>'__EFMigrationsHistory'"));
        Assert.Equal(39L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE contype='f' AND connamespace='public'::regnamespace"));
        Assert.Equal(35L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE contype='c' AND connamespace='public'::regnamespace"));
        Assert.Equal(39L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE contype='f' AND confdeltype='r' AND connamespace='public'::regnamespace"));
        Assert.Equal(48L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_index i JOIN pg_class t ON t.oid=i.indrelid WHERE t.relnamespace='public'::regnamespace AND NOT i.indisprimary AND t.relname<>'__EFMigrationsHistory'"));
        Assert.Equal(13L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_index i JOIN pg_class t ON t.oid=i.indrelid WHERE t.relnamespace='public'::regnamespace AND NOT i.indisprimary AND i.indisunique AND t.relname<>'__EFMigrationsHistory'"));
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name='Company' AND column_name='tenant_id'"));
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND udt_name IN ('bytea','json')"));
        Assert.Equal(2L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND udt_name='jsonb' AND table_name IN ('InboxMessage','OutboxMessage')"));
        Assert.Equal(6L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND column_name='version' AND data_type='bigint' AND column_default='0'"));
        Assert.Equal(0L, await database.ScalarAsync<long>("""
            SELECT count(*) FROM pg_constraint c
            JOIN pg_attribute a ON a.attrelid=c.conrelid AND a.attnum=ANY(c.conkey)
            WHERE c.contype='f' AND c.connamespace='public'::regnamespace
              AND (a.attname='tenant_id' OR a.attname LIKE '%account_id' OR a.attname='billing_invoice_id')
            """));
        var model = db.Model.GetEntityTypes().ToList();
        Assert.Equal(32, model.Count);
        Assert.Equal(6, model.Count(type => type.FindProperty("Version")?.IsConcurrencyToken == true));
        Assert.DoesNotContain(model.SelectMany(type => type.GetProperties()), property => property.GetColumnName() == "xmin");
        await db.GetService<IMigrator>().MigrateAsync("0");
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory'"));
        await db.Database.MigrateAsync();
        Assert.Equal(expected, await database.StringsAsync("SELECT table_name FROM information_schema.tables WHERE table_schema='public' AND table_type='BASE TABLE' AND table_name<>'__EFMigrationsHistory' ORDER BY table_name"));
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
        var firstTier = Tier(Guid.NewGuid());
        var secondTier = Tier(Guid.NewGuid());
        var first = Membership(company, firstTier);
        var second = Membership(company, secondTier);
        db.AddRange(company, firstTier, secondTier, first, second);
        await db.SaveChangesAsync();
        Assert.Equal(2, await db.Memberships.CountAsync());
        first.Status = MembershipStatus.ACTIVE;
        second.Status = MembershipStatus.SUSPENDED;
        await db.SaveChangesAsync();
        Assert.Equal(1, first.Version);
        var duplicate = Membership(company, firstTier);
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
    public async Task TenantCatalogs_TagsRequirementsCompositeKeysAndVersionAdvance()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var tenant = Guid.NewGuid();
        var other = Guid.NewGuid();
        var company = Company();
        var tier = Tier(tenant);
        var otherTier = Tier(other);
        var membership = Membership(company, tier);
        var tag = Tag(tenant);
        var otherTag = Tag(other);
        var requirement = Requirement(tenant);
        var otherRequirement = Requirement(other);
        db.AddRange(company, tier, otherTier, membership, tag, otherTag, requirement, otherRequirement);
        await db.SaveChangesAsync();
        tag.Description = "Changed management metadata";
        requirement.Description = "Changed requirement metadata";
        await db.SaveChangesAsync();
        Assert.Equal(1, tag.Version);
        Assert.Equal(1, requirement.Version);
        var assignment = new MembershipTagAssignment { MembershipId=membership.MembershipId, MembershipTagId=tag.MembershipTagId, AssignedByAccountId=Guid.NewGuid(), AssignedAt=Now };
        db.Add(assignment);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        db.Add(new MembershipTagAssignment { MembershipId=assignment.MembershipId, MembershipTagId=assignment.MembershipTagId, AssignedByAccountId=Guid.NewGuid(), AssignedAt=Now });
        await Reject(db.SaveChangesAsync, "23505");
        db.ChangeTracker.Clear();
        db.Add(Tier(tenant));
        await Reject(db.SaveChangesAsync, "23505");
        db.ChangeTracker.Clear();
        db.Add(Tag(tenant));
        await Reject(db.SaveChangesAsync, "23505");
        db.ChangeTracker.Clear();
        db.Add(Requirement(tenant));
        await Reject(db.SaveChangesAsync, "23505");
        Assert.Equal(2L, await database.ScalarAsync<long>("SELECT count(*) FROM \"MembershipTier\""));
        Assert.Equal(2L, await database.ScalarAsync<long>("SELECT count(*) FROM \"MembershipTag\""));
        Assert.Equal(2L, await database.ScalarAsync<long>("SELECT count(*) FROM \"MembershipRequirement\""));
    }

    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Application_RequirementSnapshotOptionalDocumentAndForeignKeySafety()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var db = database.OpenContext();
        var company = Company();
        var tenant = Guid.NewGuid();
        var requirement = Requirement(tenant);
        var application = new MembershipApplication { ApplicationId=Guid.NewGuid(), TenantId=tenant, CompanyId=company.CompanyId, SubmittedByAccountId=Guid.NewGuid(), Status=MembershipApplicationStatus.DRAFT, CreatedAt=Now, UpdatedAt=Now };
        var response = new MembershipApplicationRequirement { ApplicationRequirementId=Guid.NewGuid(), ApplicationId=application.ApplicationId, RequirementId=requirement.MembershipRequirementId, RequirementCodeSnapshot=requirement.Code, RequirementNameSnapshot=requirement.Name, RequirementTypeSnapshot=requirement.RequirementType, IsRequiredSnapshot=true, CreatedAt=Now, UpdatedAt=Now };
        var linked = Document(application, response.ApplicationRequirementId);
        var extra = Document(application, null);
        db.AddRange(company, requirement, application, response, linked, extra);
        await db.SaveChangesAsync();
        application.Status = MembershipApplicationStatus.SUBMITTED;
        requirement.Name = "New catalog name";
        requirement.Status = ActiveStatus.INACTIVE;
        await db.SaveChangesAsync();
        Assert.Equal(1, application.Version);
        Assert.Equal(1, requirement.Version);
        Assert.Equal("Original requirement", (await db.MembershipApplicationRequirements.AsNoTracking().SingleAsync()).RequirementNameSnapshot);
        Assert.Equal(2, await db.MembershipApplicationDocuments.CountAsync());
        db.ChangeTracker.Clear();
        db.Add(new MembershipApplicationRequirement { ApplicationRequirementId=Guid.NewGuid(), ApplicationId=application.ApplicationId, RequirementId=requirement.MembershipRequirementId, RequirementCodeSnapshot="duplicate", RequirementNameSnapshot="duplicate", RequirementTypeSnapshot=RequirementType.DOCUMENT, CreatedAt=Now, UpdatedAt=Now });
        await Reject(db.SaveChangesAsync, "23505");
        db.ChangeTracker.Clear();
        db.Add(Document(application, Guid.NewGuid()));
        await Reject(db.SaveChangesAsync, "23503");
        db.ChangeTracker.Clear();
        db.Add(new CompanyContact { CompanyContactId=Guid.NewGuid(), CompanyId=Guid.NewGuid(), ContactType=ContactType.EMAIL, Value="metadata", VisibilityLevel=VisibilityLevel.PRIVATE, CreatedAt=Now, UpdatedAt=Now });
        await Reject(db.SaveChangesAsync, "23503");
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
    private static MembershipTier Tier(Guid tenant) => new() { TierId=Guid.NewGuid(), TenantId=tenant, Code="STANDARD", Name="Tenant-owned tier", Status=ActiveStatus.ACTIVE, CreatedAt=Now, UpdatedAt=Now };
    private static Membership Membership(Company c, MembershipTier t) => new() { MembershipId=Guid.NewGuid(), CompanyId=c.CompanyId, TenantId=t.TenantId, TierId=t.TierId, SourceType=MembershipSourceType.ADMIN_IMPORT, Status=MembershipStatus.PENDING_FEE, CreatedAt=Now, UpdatedAt=Now };
    private static MembershipTag Tag(Guid tenant) => new() { MembershipTagId=Guid.NewGuid(), TenantId=tenant, Name="Internal label", Status=ActiveStatus.ACTIVE, CreatedAt=Now, UpdatedAt=Now };
    private static MembershipRequirement Requirement(Guid tenant) => new() { MembershipRequirementId=Guid.NewGuid(), TenantId=tenant, Code="DOCUMENT", Name="Original requirement", RequirementType=RequirementType.DOCUMENT, IsRequired=true, Status=ActiveStatus.ACTIVE, CreatedAt=Now, UpdatedAt=Now };
    private static MembershipApplicationDocument Document(MembershipApplication a, Guid? requirement) => new() { DocumentId=Guid.NewGuid(), ApplicationId=a.ApplicationId, ApplicationRequirementId=requirement, DocumentType="EVIDENCE", FileName="evidence.pdf", ObjectKey="test/evidence.pdf", ChecksumSha256=new string('b',64), UploadedAt=Now };

    private static async Task Reject(Func<CancellationToken, Task<int>> action, params string[] sqlStates)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => action(CancellationToken.None));
        Assert.Contains(Assert.IsType<PostgresException>(exception.InnerException).SqlState, sqlStates);
    }
}
