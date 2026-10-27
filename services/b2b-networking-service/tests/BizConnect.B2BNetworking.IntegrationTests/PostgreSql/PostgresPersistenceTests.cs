using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessCards;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static BizConnect.B2BNetworking.IntegrationTests.PostgreSql.PostgresCases;
namespace BizConnect.B2BNetworking.IntegrationTests.PostgreSql;

[Collection("PostgresVerification"), Trait("Category", "PostgresVerification")]
public sealed class PostgresPersistenceTests(PostgresFixture fixture)
{

    [Fact]
    public async Task Postgres_ConnectionUniqueness_IsSafe()
    {
        // Connection: Reversed Pair Race And Physical Write Rollback
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database);
            await using (var setup = database.Context()) { setup.Connections.Remove(await setup.Connections.SingleAsync()); await setup.SaveChangesAsync(); }
            var gate = new SaveRaceGate();
            await using (var f = Factory(database, w, gate))
            {
                using var a = Client(f, w.A, w.AccountA); using var b = Client(f, w.B, w.AccountB);
                await Race(gate, a.PostAsJsonAsync(Root(w.A) + "/connections", new { targetCompanyId = w.B, tenantId = w.Tenant, sourceType = "DIRECT" }),
                    b.PostAsJsonAsync(Root(w.B) + "/connections", new { targetCompanyId = w.A, tenantId = w.Tenant, sourceType = "DIRECT" }));
            }
            await using (var db = database.Context())
            {
                var cn = Assert.Single(await db.Connections.ToListAsync()); Assert.Equal(CompanyPair.Create(w.A, w.B), cn.Pair);
                Assert.Equal(cn.ConnectionId, Assert.Single(await db.ConnectionContexts.ToListAsync()).ConnectionId);
                Assert.Equal(ConnectionStatus.PENDING, Assert.Single(await db.ConnectionHistories.ToListAsync()).ToStatus); Assert.Single(await db.Outbox.ToListAsync());
            }
            await using (var f = Factory(database, w, new FailAfterSave()))
            {
                using var a = Client(f, w.A, w.AccountA);
                using var failed = await a.PostAsJsonAsync(Root(w.A) + "/connections", new { targetCompanyId = w.Other, tenantId = w.Tenant, sourceType = "DIRECT" });
                Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
            }
            await using (var db = database.Context()) { Assert.Equal(1, await db.Connections.CountAsync()); Assert.Equal(1, await db.ConnectionContexts.CountAsync()); Assert.Equal(1, await db.ConnectionHistories.CountAsync()); Assert.Equal(1, await db.Outbox.CountAsync()); }
        }
        // Connection: Lifecycle Single Transition And Context Duplicate Characterization
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database); var gate = new SaveRaceGate();
            await using (var f = Factory(database, w, gate))
            {
                using var b = Client(f, w.B, w.AccountB);
                await Race(gate, b.PostAsJsonAsync($"{Root(w.B)}/connections/{w.Connection.ConnectionId}/accept", new { expectedVersion = 0 }),
                    b.PostAsJsonAsync($"{Root(w.B)}/connections/{w.Connection.ConnectionId}/decline", new { expectedVersion = 0 }));
            }
            await using (var db = database.Context())
            {
                var cn = await db.Connections.SingleAsync(); Assert.Equal(1, cn.Version);
                Assert.Equal(cn.Status, Assert.Single(await db.ConnectionHistories.ToListAsync()).ToStatus); Assert.Single(await db.Outbox.ToListAsync());
                // Separate setup database state to characterize context additions on CONNECTED.
                db.Entry(cn).Property(x => x.Status).CurrentValue = ConnectionStatus.CONNECTED; await db.SaveChangesAsync();
            }
            var contextGate = new SaveRaceGate(afterSave: true);
            await using (var first = database.Context(contextGate))
            await using (var second = database.Context(contextGate))
            {
                async Task<int> AddContext(B2BNetworkingDbContext context)
                {
                    try
                    {
                        await new NetworkingUnitOfWork(context).ExecuteAsync(async ct =>
                        {
                            Assert.False(await context.ConnectionContexts.AnyAsync(x => x.ConnectionId == w.Connection.ConnectionId && x.TenantId == w.Tenant, ct));
                            context.ConnectionContexts.Add(ConnectionContext.Create(w.Connection.ConnectionId, w.Tenant, "DIRECT", null, Now));
                            return true;
                        }, default);
                        return 200;
                    }
                    catch (RequestFailure e) { return e.Status; }
                }
                Assert.Equal(new[] { 200, 409 }, (await Task.WhenAll(AddContext(first), AddContext(second)).WaitAsync(TimeSpan.FromSeconds(60))).Order());
                Assert.Equal(2, contextGate.BackendIds.Count);
                Assert.All(contextGate.Isolations, x => Assert.Equal(System.Data.IsolationLevel.Serializable, x));
            }
            await using (var db = database.Context()) { Assert.Single(await db.ConnectionContexts.ToListAsync()); }
            var secondTenant = Guid.NewGuid();
            await using (var setup = database.Context())
            {
                foreach (var company in new[] { w.A, w.B }) setup.Memberships.Add(new() { MembershipId = Guid.NewGuid(), CompanyId = company, TenantId = secondTenant, Status = "ACTIVE", SourceVersion = 1, UpdatedAt = Now });
                await setup.SaveChangesAsync();
            }
            var publicContextGate = new SaveRaceGate(afterSave: true);
            await using (var f = Factory(database, w, publicContextGate))
            {
                using var a = Client(f, w.A, w.AccountA); using var b = Client(f, w.B, w.AccountB);
                await Race(publicContextGate, a.PostAsJsonAsync(Root(w.A) + "/connections", new { targetCompanyId = w.B, tenantId = secondTenant, sourceType = "DIRECT" }),
                    b.PostAsJsonAsync(Root(w.B) + "/connections", new { targetCompanyId = w.A, tenantId = secondTenant, sourceType = "DIRECT" }));
            }
            // Canonical schema has no semantic UNIQUE: direct independent READ COMMITTED inserts can both commit.
            var directGate = new SaveRaceGate();
            await using (var a = database.Context(directGate)) await using (var b = database.Context(directGate))
            {
                await using var ta = await a.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
                await using var tb = await b.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);
                a.ConnectionContexts.Add(ConnectionContext.Create(w.Connection.ConnectionId, w.Tenant, "DIRECT", null, Now));
                b.ConnectionContexts.Add(ConnectionContext.Create(w.Connection.ConnectionId, w.Tenant, "DIRECT", null, Now));
                await Task.WhenAll(a.SaveChangesAsync(), b.SaveChangesAsync()).WaitAsync(TimeSpan.FromSeconds(30));
                await ta.CommitAsync(); await tb.CommitAsync();
                Assert.Equal(2, directGate.BackendIds.Count);
                Assert.All(directGate.Isolations, x => Assert.Equal(System.Data.IsolationLevel.ReadCommitted, x));
            }
            await using (var db = database.Context()) { Assert.Equal(4, await db.ConnectionContexts.CountAsync()); Assert.Equal(3, await db.ConnectionContexts.CountAsync(x => x.TenantId == w.Tenant)); }
        }
    }





}
