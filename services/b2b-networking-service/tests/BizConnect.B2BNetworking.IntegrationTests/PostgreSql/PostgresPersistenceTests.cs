using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using BizConnect.B2BNetworking.Application.BusinessCards;
using BizConnect.B2BNetworking.Application.Meetings;
using BizConnect.B2BNetworking.Application.Networking;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;
using static BizConnect.B2BNetworking.IntegrationTests.PostgreSql.PostgresCases;
namespace BizConnect.B2BNetworking.IntegrationTests.PostgreSql;

[Collection("PostgresVerification"), Trait("Category", "PostgresVerification")]
public sealed class PostgresPersistenceTests(PostgresFixture fixture)
{
    [Fact]
    public async Task Postgres_ProjectionInboxAndBusinessNeedConcurrency_AreSafe()
    {
        // Projection: Inbox: Source Versions And Concurrent Duplicate Are Idempotent And Atomic
        {
            await using var database = await fixture.DatabaseAsync(); var gate = new SaveRaceGate(); var id = Guid.NewGuid();
            var envelope = FoundationFactory.Event();
            var request = FoundationFactory.Company(id, "Version ten", version: 10) with { Event = envelope };
            async Task<ProjectionResult> Apply(UpsertCompanySearchProjectionCommand command, SaveRaceGate? synchronization = null)
            {
                await using var db = database.Context(synchronization is null ? [] : [synchronization]);
                var handler = new UpsertCompanySearchProjectionHandler(new ProjectionRepository(db),
                    new IntegrationEventProcessor(db, new Clock(), NullLogger<IntegrationEventProcessor>.Instance));
                return await handler.Handle(command, default);
            }
            var results = await Task.WhenAll(Apply(request, gate), Apply(request, gate)).WaitAsync(TimeSpan.FromSeconds(60));
            Assert.Equal(new[] { ProjectionResult.Processed, ProjectionResult.Duplicate }.Order(), results.Order());
            Assert.Equal(2, gate.BackendIds.Count);
            await Apply(FoundationFactory.Company(id, "Stale nine", version: 9));
            await Apply(FoundationFactory.Company(id, "Duplicate version ten", version: 10));
            await using (var read = database.Context())
            {
                var company = await read.Companies.SingleAsync(); Assert.Equal(10, company.SourceVersion); Assert.Equal("Version ten", company.DisplayName);
                Assert.Equal(3, await read.Inbox.CountAsync()); Assert.All(await read.Inbox.ToListAsync(), x => Assert.Equal("PROCESSED", x.Status));
            }
            var failedId = Guid.NewGuid(); var failedEnvelope = FoundationFactory.Event();
            await using (var failed = database.Context())
            {
                var processor = new IntegrationEventProcessor(failed, new Clock(), NullLogger<IntegrationEventProcessor>.Instance);
                await Assert.ThrowsAsync<InvalidOperationException>(() => processor.ProcessAsync(failedEnvelope, async ct =>
                {
                    await new ProjectionRepository(failed).UpsertAsync(new CompanySearchProjection() { CompanyId = failedId, DisplayName = "Rolled back", Status = "ACTIVE", ProfileVisibility = "PUBLIC", SourceVersion = 1, UpdatedAt = Now }, ct);
                    await failed.SaveChangesAsync(ct); throw new InvalidOperationException("Injected after actual projection write");
                }, default));
            }
            await using (var read = database.Context()) { Assert.False(await read.Companies.AnyAsync(x => x.CompanyId == failedId)); Assert.False(await read.Inbox.AnyAsync(x => x.EventId == failedEnvelope.EventId)); }
            var capability = Guid.NewGuid(); var membership = Guid.NewGuid(); var tenant = Guid.NewGuid();
            foreach (var version in new long[] { 10, 9, 10 })
            {
                await using var context = database.Context();
                var repository = new ProjectionRepository(context);
                var processor = new IntegrationEventProcessor(context, new Clock(), NullLogger<IntegrationEventProcessor>.Instance);
                await new UpsertCompanyCapabilityProjectionHandler(repository, processor).Handle(new(FoundationFactory.Event(), capability, id,
                    "Version " + version, "Allowed context", "PUBLIC", "ACTIVE", version, Now), default);
                await new UpsertCompanyMembershipProjectionHandler(repository, processor).Handle(new(FoundationFactory.Event(), membership, tenant, id, null, "ACTIVE", version, Now), default);
            }
            await using (var read = database.Context())
            {
                Assert.Equal(10, (await read.Capabilities.SingleAsync()).SourceVersion);
                Assert.Equal("Version 10", (await read.Capabilities.SingleAsync()).Name);
                Assert.Equal(10, (await read.Memberships.SingleAsync()).SourceVersion);
            }
        }
        // Real PostgreSQL full owner snapshot: Industry ordering, redaction, replay, collision and rollback.
        {
            await using var database = await fixture.DatabaseAsync(); await using var db = database.Context();
            var inbox = new IntegrationEventProcessor(db, new Clock(), NullLogger<IntegrationEventProcessor>.Instance);
            var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build();
            var authority = new BizConnect.B2BNetworking.Infrastructure.Integration.CompanyAuthority(
                new(new HttpClient(), config), db, inbox, new ProjectionRepository(db), config);
            var company = Guid.NewGuid(); var industry = Guid.NewGuid(); var capability = Guid.NewGuid(); var member = Guid.NewGuid(); var tenant = Guid.NewGuid();
            var snapshot = new CompanySnapshot(company, "Current company", "Permitted profile", null, "PUBLIC", "ACTIVE", 10, Now,
                [new(industry, "New industry", true)], [new(capability, "Private capability", "Secret marker", "PRIVATE", "ACTIVE")],
                [new(member, tenant, Guid.NewGuid(), "ACTIVE", 10, Now)]);
            Assert.Equal(ProjectionResult.Processed, await authority.ApplyAsync(snapshot, default));
            Assert.Equal(ProjectionResult.Duplicate, await authority.ApplyAsync(snapshot, default));
            await authority.ApplyAsync(snapshot with { SourceVersion = 9, Industries = [new(industry, "Stale industry", true)] }, default);
            Assert.Equal("New industry", (await db.Industries.SingleAsync()).IndustryName);
            Assert.Equal("[redacted]", (await db.Capabilities.SingleAsync()).Name);
            Assert.Equal("", (await db.Capabilities.SingleAsync()).Description);
            await authority.ApplyAsync(snapshot with { SourceVersion = 11, Status = "SUSPENDED", Industries = [] }, default);
            Assert.Empty(await db.Industries.ToListAsync());
            await authority.ApplyAsync(snapshot, default);
            Assert.Equal("SUSPENDED", (await db.Companies.SingleAsync()).Status);
            var envelope = FoundationFactory.Event();
            await inbox.ProcessAsync(envelope, _ => Task.CompletedTask, default);
            var collision = await Assert.ThrowsAsync<RequestFailure>(() => inbox.ProcessAsync(envelope with { Payload = "{\"changed\":true}" }, _ => Task.CompletedTask, default));
            Assert.Equal(409, collision.Status);
        }
        // Business Need: Version Race: Has Single Winner And Version Increment
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database); var gate = new SaveRaceGate();
            await using var f = Factory(database, w, gate); using var c = Client(f, w.A, w.AccountA);
            var path = $"{Root(w.A)}/needs/{w.Need.BusinessNeedId}";
            await Race(gate, c.PostAsJsonAsync(path + "/pause", new { expectedVersion = 1 }), c.PostAsJsonAsync(path + "/close", new { expectedVersion = 1 }));
            await using var db = database.Context(); var need = await db.BusinessNeeds.SingleAsync();
            Assert.Equal(2, need.Version); Assert.Contains(need.Status, new[] { "PAUSED", "CLOSED" }); Assert.Single(await db.Outbox.ToListAsync());
        }
        // Business Need: Scopes And Outbox: Rollback After Physical Writes
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database); var second = Guid.NewGuid();
            await using (var setup = database.Context()) { setup.Memberships.Add(new() { MembershipId = Guid.NewGuid(), CompanyId = w.A, TenantId = second, Status = "ACTIVE", SourceVersion = 1, UpdatedAt = Now }); await setup.SaveChangesAsync(); }
            await using var f = Factory(database, w, new FailAfterSave()); using var c = Client(f, w.A, w.AccountA);
            using var response = await c.PutAsJsonAsync($"{Root(w.A)}/needs/{w.Need.BusinessNeedId}", new
            {
                title = "Updated",
                description = "Replacement context",
                needType = "BUY",
                visibility = "ASSOCIATION_SCOPED",
                expectedVersion = 1,
                associationScopeTenantIds = new[] { second }
            });
            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            await using var db = database.Context(); var need = await db.BusinessNeeds.Include(x => x.Scopes).SingleAsync();
            Assert.Equal(1, need.Version); Assert.Equal(w.Tenant, Assert.Single(need.Scopes).TenantId); Assert.Equal("Verification Need", need.Title);
            Assert.Empty(await db.Outbox.ToListAsync());
        }
    }

    [Fact]
    public async Task Postgres_OpportunityAndConnectionUniqueness_AreSafe()
    {
        // Opportunity Invitation: Concurrent Duplicate: Is Single Row And Safe Conflict
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database); var gate = new SaveRaceGate();
            await using var f = Factory(database, w, gate); using var admin = Client(f, w.A, w.AccountA, w.Tenant, "ASSOCIATION_ADMIN");
            await Race(gate, admin.PostAsJsonAsync(Opp(w) + "/invitations", new { companyId = w.B }), admin.PostAsJsonAsync(Opp(w) + "/invitations", new { companyId = w.B }));
            await using var db = database.Context(); Assert.Single(await db.OpportunityInvitations.ToListAsync()); Assert.Single(await db.Outbox.ToListAsync());
        }
        // Saved Opportunity: Duplicate And Unversioned Opportunity Lifecycle Characterization
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database); var gate = new SaveRaceGate();
            await using (var f = Factory(database, w, gate))
            {
                using var c = Client(f, w.A, w.AccountA);
                await Race(gate, c.PostAsJsonAsync(Root(w.A) + "/saved-opportunities", new { objectType = "TRADE_OPPORTUNITY", objectId = w.Opportunity.TradeOpportunityId }),
                    c.PostAsJsonAsync(Root(w.A) + "/saved-opportunities", new { objectType = "TRADE_OPPORTUNITY", objectId = w.Opportunity.TradeOpportunityId }), HttpStatusCode.Created);
            }
            var lifecycle = new SaveRaceGate();
            await using (var f = Factory(database, w, lifecycle))
            {
                using var admin = Client(f, w.A, w.AccountA, w.Tenant, "ASSOCIATION_ADMIN");
                await Race(lifecycle, admin.PostAsJsonAsync(Opp(w) + "/close", new { }), admin.PostAsJsonAsync(Opp(w) + "/cancel", new { }));
            }
            await using var db = database.Context(); Assert.Single(await db.SavedOpportunities.ToListAsync());
            Assert.Contains((await db.TradeOpportunities.SingleAsync()).Status, new[] { "CLOSED", "CANCELLED" });
            Assert.Single(await db.Outbox.ToListAsync()); // Serializable protects this overlapping race, not client stale versions.
        }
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
                Assert.Equal("PENDING", Assert.Single(await db.ConnectionHistories.ToListAsync()).ToStatus); Assert.Single(await db.Outbox.ToListAsync());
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
                db.Entry(cn).Property(x => x.Status).CurrentValue = "CONNECTED"; await db.SaveChangesAsync();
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

    [Fact]
    public async Task Postgres_MessagingConcurrencyAndPrivacy_AreSafe()
    {
        // Conversation: Concurrent Open And Real Provider Private Message Authorization
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database, true); var gate = new SaveRaceGate();
            await using var f = Factory(database, w, gate); using var a = Client(f, w.A, w.AccountA); using var b = Client(f, w.B, w.AccountB);
            var path = $"{Root(w.A)}/connections/{w.Connection.ConnectionId}/conversation";
            await Race(gate, a.PostAsJsonAsync(path, new { }), b.PostAsJsonAsync($"{Root(w.B)}/connections/{w.Connection.ConnectionId}/conversation", new { }));
            Guid id; await using (var db = database.Context())
            {
                var cn = Assert.Single(await db.Conversations.ToListAsync()); id = cn.ConversationId;
                db.Messages.Add(Message.Send(id, w.AccountA, w.A, "TEXT", "Generated private test text", null, 0, 10000, Now)); await db.SaveChangesAsync();
            }
            using var allowed = await b.GetAsync($"{Root(w.B)}/conversations/{id}/messages"); Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
            var page = (await allowed.Content.ReadFromJsonAsync<PagedResult<Application.Messaging.MessageView>>())!; Assert.Single(page.Items);
            using var outsider = Client(f, w.Other, Guid.NewGuid()); using var admin = Client(f, w.A, w.AccountA, w.Tenant, "ASSOCIATION_ADMIN");
            using var denied = await outsider.GetAsync($"{Root(w.Other)}/conversations/{id}/messages"); Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
            using var administrative = await admin.GetAsync($"{Root(w.A)}/conversations/{id}/messages"); Assert.Equal(HttpStatusCode.Forbidden, administrative.StatusCode);
            // Preserve production matching dependency behavior on the real provider.
            using var ai = await a.PostAsJsonAsync($"{Root(w.A)}/needs/{w.Need.BusinessNeedId}/recommendations", new { tenantId = w.Tenant });
            Assert.Equal(HttpStatusCode.ServiceUnavailable, ai.StatusCode); Assert.Contains("AI_B2B_MATCHING_CONTRACT_REQUIRED", await ai.Content.ReadAsStringAsync());
        }
        // Message Receipt: Concurrent Delivered Read: Is Single Monotonic Row With Explicit Retry
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database, true);
            var conversation = Conversation.Open(w.Connection, w.A, Now); var message = Message.Send(conversation.ConversationId, w.AccountA, w.A, "TEXT", "Generated test text", null, 0, 10000, Now);
            await using (var db = database.Context()) { db.Conversations.Add(conversation); db.Messages.Add(message); await db.SaveChangesAsync(); }
            var gate = new SaveRaceGate(); var clock = new Clock(); await using var f = Factory(database, w, gate, clock); using var b = Client(f, w.B, w.AccountB);
            var path = $"{Root(w.B)}/conversations/{conversation.ConversationId}/messages/{message.MessageId}";
            await Race(gate, b.PostAsJsonAsync(path + "/delivered", new { }), b.PostAsJsonAsync(path + "/read", new { }));
            using (var retry = await b.PostAsJsonAsync(path + "/read", new { })) Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
            clock.UtcNow = Now.AddHours(-1);
            using (var older = await b.PostAsJsonAsync(path + "/delivered", new { })) Assert.Equal(HttpStatusCode.OK, older.StatusCode);
            await using var read = database.Context(); var receipt = Assert.Single(await read.MessageReceipts.ToListAsync());
            Assert.Equal(w.AccountB, receipt.RecipientAccountId); Assert.NotNull(receipt.ReadAt); Assert.Equal(Now, receipt.DeliveredAt); Assert.True(receipt.DeliveredAt <= receipt.ReadAt);
        }
    }

    [Fact]
    public async Task Postgres_MeetingAndOutcomeConcurrency_AreSafe()
    {
        // Meeting: Participant Confirmation And Version Races Preserve Committed History
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database, true); var meeting = await Meeting(database, w, true);
            var newAccount = Guid.NewGuid(); var addGate = new SaveRaceGate();
            await using (var f = Factory(database, w, addGate))
            {
                f.Meetings.Accounts[newAccount] = w.B; using var a = Client(f, w.A, w.AccountA);
                await Race(addGate, a.PostAsJsonAsync($"{Root(w.A)}/meetings/{meeting.MeetingId}/participants", new { companyId = w.B, accountId = newAccount }),
                    a.PostAsJsonAsync($"{Root(w.A)}/meetings/{meeting.MeetingId}/participants", new { companyId = w.B, accountId = newAccount }));
            }
            var confirm = new SaveRaceGate();
            await using (var f = Factory(database, w, confirm))
            {
                using var first = Client(f, w.B, w.AccountB); using var second = Client(f, w.B, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));
                var path = $"{Root(w.B)}/meetings/{meeting.MeetingId}/accept";
                await Race(confirm, first.PostAsJsonAsync(path, new { }), second.PostAsJsonAsync(path, new { }));
            }
            await using (var db = database.Context())
            {
                Assert.Equal(4, await db.MeetingParticipants.CountAsync()); Assert.Equal("CONFIRMED", (await db.Meetings.SingleAsync()).Status);
                Assert.Equal(1, (await db.Meetings.SingleAsync()).Version); Assert.Single(await db.MeetingHistories.Where(x => x.EventType == "CONFIRMED").ToListAsync());
            }
            var lifecycle = new SaveRaceGate();
            await using (var f = Factory(database, w, lifecycle))
            {
                using var a = Client(f, w.A, w.AccountA);
                await Race(lifecycle, a.PostAsJsonAsync($"{Root(w.A)}/meetings/{meeting.MeetingId}/reschedule", new { expectedVersion = 1, startsAt = Now.AddDays(2), endsAt = Now.AddDays(2).AddHours(1) }),
                    a.PostAsJsonAsync($"{Root(w.A)}/meetings/{meeting.MeetingId}/cancel", new { expectedVersion = 1 }));
            }
            await using (var db = database.Context()) { Assert.Equal(2, (await db.Meetings.SingleAsync()).Version); Assert.Equal(2, await db.MeetingHistories.CountAsync()); Assert.Equal(2, await db.Outbox.CountAsync()); }
        }
        // Outcome Confirmation: Duplicate And Different Company Responses And Multiple Outcomes
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database, true);
            var outcome = ConnectionOutcome.Report(w.Connection.ConnectionId, w.A, "FOLLOW_UP", null, Now);
            await using (var db = database.Context())
            {
                db.ConnectionOutcomes.Add(outcome); db.ConnectionOutcomes.Add(ConnectionOutcome.Report(w.Connection.ConnectionId, w.B, "OTHER", null, Now)); await db.SaveChangesAsync();
            }
            var gate = new SaveRaceGate(); await using var f = Factory(database, w, gate); using var b = Client(f, w.B, w.AccountB); using var a = Client(f, w.A, w.AccountA);
            var path = $"/outcomes/{outcome.ConnectionOutcomeId}/responses";
            await Race(gate, b.PostAsJsonAsync(Root(w.B) + path, new { status = "CONFIRMED" }), b.PostAsJsonAsync(Root(w.B) + path, new { status = "ACKNOWLEDGED" }), HttpStatusCode.Created);
            using (var other = await a.PostAsJsonAsync(Root(w.A) + path, new { status = "ACKNOWLEDGED" })) Assert.Equal(HttpStatusCode.Created, other.StatusCode);
            await using var read = database.Context(); Assert.Equal(2, await read.ConnectionOutcomes.CountAsync());
            var confirmations = await read.OutcomeConfirmations.ToListAsync(); Assert.Equal(2, confirmations.Count); Assert.Equal(2, confirmations.Select(x => x.CompanyId).Distinct().Count());
            Assert.Equal(2, await read.Outbox.CountAsync());
        }
    }

    [Fact]
    public async Task Postgres_QrHashJsonbAndTransactionalRollback_AreSafe()
    {
        // Business Card: Bytea Unique And Token Lookup Revoked Expired And No Plaintext Persistence
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database, true); var clock = new Clock();
            await using var f = Factory(database, w, clock: clock); using var a = Client(f, w.A, w.AccountA); using var anonymous = f.CreateClient();
            var card = await Ok<IssuedBusinessCardView>(a.PostAsJsonAsync(Root(w.A) + "/business-cards", new { displayName = "Verification owner", expiresAt = Now.AddHours(1) }), HttpStatusCode.Created);
            var resolved = await Ok<BusinessCardQrView>(anonymous.PostAsJsonAsync("/api/b2b/business-cards/resolve", new { qrToken = card.QrToken }));
            Assert.Equal(card.Card.BusinessCardId, resolved.BusinessCardId);
            await using (var db = database.Context())
            {
                var stored = await db.BusinessCards.SingleAsync(); Assert.True(BusinessCardTokens.Hash(card.QrToken).SequenceEqual(stored.QrTokenHash));
                Assert.DoesNotContain(await db.Outbox.ToListAsync(), x => x.Payload.Contains(card.QrToken));
                Assert.DoesNotContain(await db.Inbox.ToListAsync(), x => x.Payload.Contains(card.QrToken));
            }
            // Actual hash bytes, duplicate write and sanitized Application mapping, followed by a fresh verification read.
            await using (var duplicate = database.Context())
            {
                var uow = new OutcomeAndCardUnitOfWork(duplicate);
                var error = await Assert.ThrowsAsync<RequestFailure>(() => uow.ExecuteAsync(ct =>
                {
                    duplicate.BusinessCards.Add(BusinessCard.Issue(w.A, w.AccountA, "Duplicate", null, BusinessCardTokens.Hash(card.QrToken), Now, null)); return Task.FromResult(true);
                }, default));
                Assert.Equal(409, error.Status); Assert.Equal("BUSINESS_CARD_ISSUANCE_CONFLICT", error.Code);
            }
            clock.UtcNow = Now.AddHours(1);
            using (var expired = await anonymous.PostAsJsonAsync("/api/b2b/business-cards/resolve", new { qrToken = card.QrToken })) Assert.Equal(HttpStatusCode.NotFound, expired.StatusCode);
            clock.UtcNow = Now;
            using (var revoked = await a.PostAsJsonAsync($"{Root(w.A)}/business-cards/{card.Card.BusinessCardId}/revoke", new { })) Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
            using (var denied = await anonymous.PostAsJsonAsync("/api/b2b/business-cards/resolve", new { qrToken = card.QrToken })) Assert.Equal(HttpStatusCode.NotFound, denied.StatusCode);
            var columns = await PostgresCatalogTests.Query(database, "SELECT column_name FROM information_schema.columns WHERE table_schema='public' AND table_name='BusinessCard'");
            Assert.DoesNotContain(columns, x => x[0] is "QrToken" or "PlaintextToken");
            await using (var db = database.Context()) { Assert.Equal(1, await db.BusinessCards.CountAsync()); }
        }
        // Jsonb Timestamptz: Real Roundtrip And Meeting Outcome Card Outbox Atomicity
        {
            await using var database = await fixture.DatabaseAsync(); var w = await Seed(database, true);
            const string payload = """{"object":{"enabled":true},"values":[1,2],"number":7.5,"name":"verification"}""";
            var eventId = Guid.NewGuid(); var outboxId = Guid.NewGuid();
            await using (var db = database.Context())
            {
                db.Inbox.Add(new() { EventId = eventId, EventType = "Verification", ProducerService = "Test", PayloadVersion = 1, Payload = payload, OccurredAt = Now, ReceivedAt = Now });
                db.Outbox.Add(new() { EventId = outboxId, EventType = "Verification", PayloadVersion = 1, Payload = payload, OccurredAt = Now });
                await db.SaveChangesAsync();
            }
            await using (var db = database.Context())
            {
                foreach (var stored in new[] { (await db.Inbox.SingleAsync()).Payload, (await db.Outbox.SingleAsync()).Payload })
                {
                    using var json = JsonDocument.Parse(stored); Assert.True(json.RootElement.GetProperty("object").GetProperty("enabled").GetBoolean());
                    Assert.Equal(2, json.RootElement.GetProperty("values").GetArrayLength()); Assert.Equal(7.5, json.RootElement.GetProperty("number").GetDouble());
                }
                Assert.Equal(Now, (await db.Inbox.SingleAsync()).OccurredAt); Assert.Equal(Now, (await db.Outbox.SingleAsync()).OccurredAt);
                Assert.Equal("PENDING", (await db.Outbox.SingleAsync()).Status); Assert.Null((await db.Outbox.SingleAsync()).PublishedAt);
            }
            await using (var f = Factory(database, w, new FailAfterSave()))
            {
                using var a = Client(f, w.A, w.AccountA);
                using var meeting = await a.PostAsJsonAsync($"{Root(w.A)}/connections/{w.Connection.ConnectionId}/meetings", new
                {
                    title = "Verification meeting",
                    meetingType = "OFFLINE",
                    locationText = "Test room",
                    startsAt = Now.AddDays(1),
                    endsAt = Now.AddDays(1).AddHours(1),
                    invitedParticipants = new[] { new { companyId = w.B, accountId = w.AccountB } }
                });
                Assert.Equal(HttpStatusCode.InternalServerError, meeting.StatusCode);
                using var outcome = await a.PostAsJsonAsync($"{Root(w.A)}/connections/{w.Connection.ConnectionId}/outcomes", new { outcomeType = "OTHER" });
                Assert.Equal(HttpStatusCode.InternalServerError, outcome.StatusCode);
                using var card = await a.PostAsJsonAsync(Root(w.A) + "/business-cards", new { displayName = "Verification owner" });
                Assert.Equal(HttpStatusCode.InternalServerError, card.StatusCode);
            }
            await using (var db = database.Context())
            {
                Assert.Empty(await db.Meetings.ToListAsync()); Assert.Empty(await db.MeetingParticipants.ToListAsync()); Assert.Empty(await db.MeetingHistories.ToListAsync());
                Assert.Empty(await db.ConnectionOutcomes.ToListAsync()); Assert.Empty(await db.BusinessCards.ToListAsync());
                Assert.Equal(1, await db.Outbox.CountAsync()); Assert.Equal(1, await db.Inbox.CountAsync()); Assert.Equal("PENDING", (await db.Outbox.SingleAsync()).Status);
            }
        }
    }


}
