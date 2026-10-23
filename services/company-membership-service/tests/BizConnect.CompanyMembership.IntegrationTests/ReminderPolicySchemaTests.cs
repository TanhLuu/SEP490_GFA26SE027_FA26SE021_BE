using BizConnect.CompanyMembership.Infrastructure.Persistence;
using BizConnect.Tenancy;
using Npgsql;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

/// <summary>A3 storage: the reminder schedule is association data (its schema) with row-level security and a bounded schedule.</summary>
[Collection("PostgreSQL")]
public sealed class ReminderPolicySchemaTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Reminder_policy_lives_in_the_association_schema_with_row_security_and_bounds()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var registry = new TenantSchemaRegistry(NpgsqlDataSource.Create(database.Connection), TimeProvider.System, "public.membership_tenant_schemas");
        var provisioner = new TenantSchemaProvisioner(database.Connection, registry,
            (connection, schema) => new CompanyMembershipAssociationDbContext(TenantSchemaProvisioner.Options<CompanyMembershipAssociationDbContext>(connection, schema)),
            "membership-tenant-schema", MembershipAssociationBaseline.InitializeAsync);
        var tenant = Guid.NewGuid();
        Assert.Equal("READY", (await provisioner.EnsureAsync(tenant, default)).Status);
        var schema = TenantSchemaNames.For(tenant);
        Assert.Equal(1L, await database.ScalarAsync<long>($"SELECT count(*) FROM pg_policies WHERE schemaname = '{schema}' AND tablename = 'MembershipReminderPolicy'"));
        Assert.Equal(1L, await database.ScalarAsync<long>("SELECT count(*) FROM pg_policies WHERE schemaname = 'public' AND tablename = 'MembershipReminderPolicy'"));
        await database.ScalarAsync<int>($"INSERT INTO \"{schema}\".\"MembershipReminderPolicy\" (tenant_id, days_before, updated_by_account_id, updated_at, version) VALUES ('{tenant}', '{{30,7,1}}', '{Guid.NewGuid()}', now(), 1) RETURNING 1");
        await Assert.ThrowsAnyAsync<PostgresException>(() => database.ScalarAsync<int>($"INSERT INTO \"{schema}\".\"MembershipReminderPolicy\" (tenant_id, days_before, updated_by_account_id, updated_at, version) VALUES ('{Guid.NewGuid()}', '{{90}}', '{Guid.NewGuid()}', now(), 1) RETURNING 1"));
    }
}
