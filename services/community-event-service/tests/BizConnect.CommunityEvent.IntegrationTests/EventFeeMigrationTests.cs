using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class EventFeeMigrationTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    [Fact(DisplayName = "IT-COMMUNITY-007: Fee migration adds numeric(18,2) to every existing association schema")]
    public async Task Existing_association_schemas_receive_fee_column()
    {
        await using var db = fixture.Open();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261107161039_AddAssociationNotices");
        var first = "t_" + Guid.NewGuid().ToString("N");
        var second = "t_" + Guid.NewGuid().ToString("N");
        // Schema names contain only this test's generated UUIDs.
        await fixture.Execute($"CREATE SCHEMA {first}; CREATE TABLE {first}.events(event_id uuid); CREATE SCHEMA {second}; CREATE TABLE {second}.events(event_id uuid);");
        await migrator.MigrateAsync();
        var count = await fixture.Scalar($"""
            SELECT count(*) FROM information_schema.columns
            WHERE table_schema IN ('public','{first}','{second}') AND table_name='events'
              AND column_name='fee_amount' AND is_nullable='YES' AND numeric_precision=18 AND numeric_scale=2
            """);
        Assert.Equal(3L, Convert.ToInt64(count));
    }
}
