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
    public async Task Migration2_UpgradesExistingData_RollsBackAndReapplies_AndEnforcesInvitationLinks()
    {
        // Later migrations are deliberately irreversible (removed legacy data must be restored from backup), so this
        // upgrade path starts empty at migration1 instead of downgrading from head; migration2 itself still rolls back.
        await using var database = await fixture.CreateDatabaseAsync(migrate: false); await using var db = database.OpenContext();
        var migrator = db.GetService<IMigrator>();
        const string initial = "20261003122646_InitialCompanyMembershipSchema";
        const string invitations = "20261003142857_AddMembershipInvitationApplicationLink";
        await migrator.MigrateAsync(initial);
        Assert.Single(await db.Database.GetAppliedMigrationsAsync());
        Assert.Equal(277L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_schema='public' AND table_name<>'__EFMigrationsHistory'"));
        var now = DateTimeOffset.UtcNow; var companyId = Guid.NewGuid(); var appId = Guid.NewGuid(); var actor = Guid.NewGuid(); var tenant = Guid.NewGuid();
        // Pre-upgrade rows are inserted against migration1's actual shape, not the current EF model.
        await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO ""Company"" (company_id,tax_id,legal_name,display_name,status,created_at,updated_at,version)
            VALUES ({companyId},'0123456789','Legal','Preserved','ACTIVE',{now},{now},0)");  // Valid tax format: a later CHECK rejects malformed legacy values.
        await db.Database.ExecuteSqlInterpolatedAsync($@"INSERT INTO ""MembershipApplication"" (application_id,tenant_id,company_id,status,submitted_by_account_id,created_at,updated_at,version)
            VALUES ({appId},{tenant},{companyId},'DRAFT',{actor},{now},{now},0)");
        await migrator.MigrateAsync(invitations);
        Assert.Equal("YES", await database.ScalarAsync<string>("SELECT is_nullable FROM information_schema.columns WHERE table_name='MembershipApplication' AND column_name='invitation_id'"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_constraint WHERE conname='FK_MembershipApplication_MembershipInvitation_invitation_id' AND confdeltype='r'"));
        // Migration2 rolls back and reapplies without losing the existing rows.
        await migrator.MigrateAsync(initial);
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.columns WHERE table_name='MembershipApplication' AND column_name='invitation_id'"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM \"MembershipApplication\""));
        await migrator.MigrateAsync(invitations);
        await db.Database.MigrateAsync(); db.ChangeTracker.Clear();
        Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        Assert.Equal(0L, await database.ScalarAsync<long>("SELECT count(*) FROM information_schema.tables WHERE table_schema='public' AND table_name='MembershipContact'"));
        Assert.Null((await db.MembershipApplications.SingleAsync()).InvitationId);
        Assert.Equal("Preserved", (await db.Companies.SingleAsync()).DisplayName);
        Assert.Equal("0123456789", (await db.Companies.SingleAsync()).TaxId);
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_index i JOIN pg_class c ON c.oid=i.indexrelid WHERE c.relname='IX_MembershipApplication_invitation_id' AND i.indisunique"));
        var invitation = new MembershipInvitation { InvitationId = Guid.NewGuid(), TenantId = tenant, CompanyId = companyId, InvitedByAccountId = actor, Status = MembershipInvitationStatus.ACCEPTED, CreatedAt = now };
        db.Add(invitation); await db.SaveChangesAsync();
        var linked = NewApplication(); linked.InvitationId = invitation.InvitationId;
        db.AddRange(linked, NewApplication(), NewApplication()); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var duplicate = NewApplication(); duplicate.InvitationId = invitation.InvitationId; db.Add(duplicate);
        await Rejected("23505"); db.ChangeTracker.Clear();
        var invalid = NewApplication(); invalid.InvitationId = Guid.NewGuid(); db.Add(invalid);
        await Rejected("23503"); db.ChangeTracker.Clear();
        db.Remove(await db.MembershipInvitations.SingleAsync()); await Rejected("23001"); db.ChangeTracker.Clear();
        MembershipApplication NewApplication() => new() { ApplicationId = Guid.NewGuid(), TenantId = tenant, CompanyId = companyId, Status = MembershipApplicationStatus.DRAFT, SubmittedByAccountId = actor, CreatedAt = now, UpdatedAt = now };
        async Task Rejected(string state)
        {
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            Assert.Equal(state, Assert.IsType<PostgresException>(error.InnerException).SqlState);
        }
    }
}
