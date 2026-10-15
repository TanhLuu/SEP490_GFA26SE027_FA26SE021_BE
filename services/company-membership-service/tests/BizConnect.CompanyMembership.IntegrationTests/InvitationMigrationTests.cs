using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;
namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class InvitationMigrationTests(PostgreSqlFixture fixture)
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Migration2_UpgradesExistingData_RollsBackAndReapplies_AndEnforcesLinkAndPrimaryConstraints()
    {
        await using var database = await fixture.CreateDatabaseAsync(); await using var db = database.OpenContext();
        var migrator = db.GetService<IMigrator>();
        const string initial = "20261003122646_InitialCompanyMembershipSchema";
        await migrator.MigrateAsync(initial);
        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(277L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name<>'__EFMigrationsHistory'"));
        var now = DateTimeOffset.UtcNow; var companyId = Guid.NewGuid(); var appId = Guid.NewGuid(); var actor = Guid.NewGuid();
        var company = new Company { CompanyId = companyId, TaxId = "migration-preserved", LegalName = "Legal", DisplayName = "Preserved", Status = CompanyStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        var package = new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = Guid.NewGuid(), Code = "PACKAGE", Name = "Package", Status = ActiveStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        db.AddRange(company, package); await db.SaveChangesAsync();
        // This pre-upgrade row is inserted against migration1's actual shape, not the new EF model.
        await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO ""MembershipApplication"" (application_id,tenant_id,company_id,status,submitted_by_account_id,created_at,updated_at,version)
            VALUES ({appId},{package.TenantId},{companyId},'DRAFT',{actor},{now},{now},0)");
        await db.Database.MigrateAsync(); db.ChangeTracker.Clear();
        Assert.Equal(3, (await db.Database.GetAppliedMigrationsAsync()).Count());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(281L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name<>'__EFMigrationsHistory'"));
        Assert.Null((await db.MembershipApplications.SingleAsync()).InvitationId);
        Assert.Equal("Preserved", (await db.Companies.SingleAsync()).DisplayName);
        Assert.Equal("YES", await database.ScalarAsync<string>("SELECT is_nullable FROM information_schema.columns WHERE table_name='MembershipApplication' AND column_name='invitation_id'"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE conname='FK_MembershipApplication_MembershipInvitation_invitation_id' AND confdeltype='r'"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_index i JOIN pg_class c ON c.oid=i.indexrelid WHERE c.relname='IX_MembershipApplication_invitation_id' AND i.indisunique"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_index i JOIN pg_class c ON c.oid=i.indexrelid WHERE c.relname='IX_MembershipContact_Primary' AND i.indisunique AND pg_get_expr(i.indpred,i.indrelid) LIKE '%is_primary%'"));
        await migrator.MigrateAsync(initial); await db.Database.MigrateAsync(); db.ChangeTracker.Clear();
        Assert.Null((await db.MembershipApplications.SingleAsync()).InvitationId);
        Assert.Equal("migration-preserved", (await db.Companies.SingleAsync()).TaxId);
        var invitation = new MembershipInvitation { InvitationId = Guid.NewGuid(), TenantId = package.TenantId, CompanyId = companyId, InvitedByAccountId = actor, Status = MembershipInvitationStatus.ACCEPTED, CreatedAt = now };
        db.Add(invitation); await db.SaveChangesAsync();
        var linked = NewApplication(); linked.InvitationId = invitation.InvitationId;
        db.AddRange(linked, NewApplication(), NewApplication()); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var duplicate = NewApplication(); duplicate.InvitationId = invitation.InvitationId; db.Add(duplicate);
        await Rejected("23505"); db.ChangeTracker.Clear();
        var invalid = NewApplication(); invalid.InvitationId = Guid.NewGuid(); db.Add(invalid);
        await Rejected("23503"); db.ChangeTracker.Clear();
        db.Remove(await db.MembershipInvitations.SingleAsync()); await Rejected("23001"); db.ChangeTracker.Clear();
        // Membership exists ONLY as a persistence fixture for index verification, not a Phase4A business workflow.
        var membership = new Membership { MembershipId = Guid.NewGuid(), TenantId = package.TenantId, CompanyId = companyId, PackageId = package.PackageId,
            SourceType = MembershipSourceType.ADMIN_IMPORT, Status = MembershipStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        db.Add(membership); await db.SaveChangesAsync();
        Assert.Empty(await db.MembershipContacts.ToArrayAsync()); // zero primary is allowed
        var primary = Contact(true); var secondary = Contact(false);
        db.AddRange(primary, secondary, Contact(false)); await db.SaveChangesAsync();
        secondary.IsPrimary = true; await Rejected("23505"); db.ChangeTracker.Clear();
        var contacts = await db.MembershipContacts.ToArrayAsync();
        Assert.Equal(3, contacts.Length); Assert.Single(contacts, x => x.IsPrimary);
        var duplicatePrimary = Contact(true); db.Add(duplicatePrimary); await Rejected("23505"); db.ChangeTracker.Clear();
        var otherTenant = Guid.NewGuid(); var otherPackage = new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = otherTenant, Code = "OTHER", Name = "Other", Status = ActiveStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        var otherMembership = new Membership { MembershipId = Guid.NewGuid(), TenantId = otherTenant, CompanyId = companyId, PackageId = otherPackage.PackageId, SourceType = MembershipSourceType.ADMIN_IMPORT, Status = MembershipStatus.ACTIVE, CreatedAt = now, UpdatedAt = now };
        var otherPrimary = Contact(true); otherPrimary.MembershipId = otherMembership.MembershipId;
        db.AddRange(otherPackage, otherMembership, otherPrimary); await db.SaveChangesAsync();
        Assert.Equal(2, await db.MembershipContacts.CountAsync(x => x.IsPrimary));
        MembershipApplication NewApplication() => new() { ApplicationId = Guid.NewGuid(), TenantId = package.TenantId, CompanyId = companyId, Status = MembershipApplicationStatus.DRAFT, SubmittedByAccountId = actor, CreatedAt = now, UpdatedAt = now };
        MembershipContact Contact(bool isPrimary) => new() { MembershipContactId = Guid.NewGuid(), MembershipId = membership.MembershipId, FullName = "Contact metadata", IsPrimary = isPrimary, CreatedAt = now };
        async Task Rejected(string state)
        {
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(state, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        }
    }
}
