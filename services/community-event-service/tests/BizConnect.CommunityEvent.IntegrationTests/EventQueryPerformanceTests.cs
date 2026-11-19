using System.Data.Common;
using System.Diagnostics;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;
using Xunit.Abstractions;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class EventQueryPerformanceTests(CommunityDatabase fixture, ITestOutputHelper output) : IClassFixture<CommunityDatabase>
{
    private sealed class Queries : DbCommandInterceptor
    {
        public readonly List<(string Sql, NpgsqlParameter[] Parameters)> Commands = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data,
            InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            Commands.Add((command.CommandText, command.Parameters.Cast<NpgsqlParameter>().Select(p => p.Clone()).ToArray()));
            return ValueTask.FromResult(result);
        }
    }

    [Fact]
    public async Task EventPageUsesTwoRoundTripsAndExistingIndexesWithTenThousandRegistrations()
    {
        var tenant = Guid.NewGuid();
        var account = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using (var seed = fixture.Open())
        {
            for (var i = 0; i < 100; i++)
            {
                var item = new Event { EventId = Guid.NewGuid(), TenantId = tenant, Title = "Performance fixture", Visibility = ContentVisibility.PUBLIC,
                    Status = EventStatus.OPEN, StartsAt = now.AddDays(1).AddMinutes(i), EndsAt = now.AddDays(2), CreatedByAccountId = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now };
                seed.Add(item);
                for (var j = 0; j < 100; j++) seed.Add(new EventRegistration { RegistrationId = Guid.NewGuid(), EventId = item.EventId,
                    AccountId = j == 0 ? account : Guid.NewGuid(), CompanyId = Guid.NewGuid(), RegisteredAt = now,
                    Status = j < 30 ? EventRegistrationStatus.CONFIRMED : j < 40 ? EventRegistrationStatus.WAITLISTED : EventRegistrationStatus.CANCELLED });
            }
            await seed.SaveChangesAsync();
        }
        var queries = new Queries();
        await using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>()
            .UseNpgsql(fixture.ConnectionString).AddInterceptors(queries).Options);
        var store = new EventStore(db, TimeProvider.System);
        var participant = new EventParticipantContext(tenant, account, Guid.NewGuid(), true, Guid.NewGuid(), true);
        await store.ListAsync(tenant, new(1, 20), participant, default);
        var samples = new List<double>();
        for (var i = 0; i < 30; i++)
        {
            queries.Commands.Clear();
            var timer = Stopwatch.StartNew();
            var page = await store.ListAsync(tenant, new(1, 20), participant, default);
            samples.Add(timer.Elapsed.TotalMilliseconds);
            Assert.Equal(100, page.TotalCount);
            Assert.Equal(20, page.Items.Count);
            Assert.Equal(2, queries.Commands.Count);
        }
        output.WriteLine("event-page-ms=" + string.Join(",", samples.Select(x => x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture))));
        await using var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        var sql = queries.Commands.Last();
        await using var explain = new NpgsqlCommand("EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) " + sql.Sql, connection);
        explain.Parameters.AddRange(sql.Parameters);
        output.WriteLine("event-page-plan=" + await explain.ExecuteScalarAsync());
        await using var indexes = new NpgsqlCommand("SELECT count(*) FROM pg_indexes WHERE schemaname='public' AND indexname = ANY($1)", connection);
        indexes.Parameters.AddWithValue(new[] { "IX_survey_answers_question_id", "IX_survey_answer_options_option_id", "IX_attendances_registration_id" });
        Assert.Equal(3L, await indexes.ExecuteScalarAsync());
    }
}
