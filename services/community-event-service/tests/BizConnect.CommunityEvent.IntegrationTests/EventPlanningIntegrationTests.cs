using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.EventPlanning;
using BizConnect.CommunityEvent.Application.EventPlanning.Commands.RequestEventPlanProposal;
using BizConnect.CommunityEvent.Application.EventPlanning.Commands.ConfirmEventPlanProposal;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.External;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class EventPlanningIntegrationTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UtcNow.AddDays(2);
    private static EventConfiguration Configuration => new("Human edited title", Start, Start.AddHours(2), "PUBLIC", true, 25,
        Start.AddDays(-1), Start.AddHours(-1), "Only reviewed description",
        Schedule: [new("Reviewed agenda", Start, Start.AddHours(1), 1)]);
    private static EventPlanProposal Proposal => new("AI title", "AI description", ["Topic"], [new("Agenda", "Discussion", Start, Start.AddHours(1))],
        ["Advisory audience"], ["Checklist"], ["Risk"]);
    private static string Route(ContentTestHost host, string operation) => $"/api/tenants/{host.Tenant}/event-planning/{operation}";

    [Fact]
    public async Task GenerateDispatchesOnceOutsideTransactionAndNeverMutatesDatabase()
    {
        var ai = new Ai();
        await using var host = new ContentTestHost(planning: ai);
        using var identity = await host.InitializeAsync();
        var calls = new CqrsDispatchTests.Calls();
        await using var instrumented = host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(calls);
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(CqrsDispatchTests.DispatchProbe<,>));
            services.RemoveAll<IAiEventPlanningClient>();
            services.AddScoped<IAiEventPlanningClient>(sp => new OutsideTransaction(sp.GetRequiredService<CommunityEventDbContext>(), ai));
        }));
        using var client = instrumented.CreateClient();
        client.DefaultRequestHeaders.Authorization = identity.DefaultRequestHeaders.Authorization;
        host.Sql.Commands.Clear();
        using var response = await client.PostAsJsonAsync(Route(host, "proposals"), new EventPlanningRequest(" Goal ", ExpectedAttendees: 100));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(nameof(RequestEventPlanProposalCommand), Assert.Single(calls.Names));
        Assert.Equal(1, ai.Calls);
        Assert.Equal(host.Tenant, ai.Context!.TenantId);
        Assert.Equal("Goal", ai.Context.Input.Goal);
        Assert.True(ai.Token.CanBeCanceled);
        Assert.Empty(host.Sql.Commands);
        await EmptyDatabase(host);
    }

    [Fact]
    public async Task GenerateDeniesUntrustedActorsBeforeAiAndAllowsExplicitTenantStaff()
    {
        var ai = new Ai();
        await using var host = new ContentTestHost(planning: ai);
        using var admin = await host.InitializeAsync();
        using var anonymous = host.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync(Route(host, "proposals"), new { goal = "Goal", role = "ASSOCIATION_ADMIN" })).StatusCode);
        using var wrong = host.Client(tenant: Guid.NewGuid());
        using var missing = host.Client("CUSTOM", scope: "TENANT");
        using var unit = host.Client("CUSTOM", scope: "UNIT", unit: Guid.NewGuid(), planningPermissions: true);
        foreach (var client in new[] { wrong, missing, unit })
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Route(host, "proposals"), new { goal = "Goal", permission = "COMMUNITY_EVENT_AI_PLAN" })).StatusCode);
        Assert.Equal(0, ai.Calls);
        using var staff = host.Client("CUSTOM", scope: "TENANT", planningPermissions: true);
        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsJsonAsync(Route(host, "proposals"), new EventPlanningRequest("Goal"))).StatusCode);
        Assert.Equal(1, ai.Calls);
        await EmptyDatabase(host);
    }

    [Fact]
    public async Task ProductionUnavailableAndDependencyFailuresAreSanitizedWithoutMutations()
    {
        await using var unavailable = new ContentTestHost();
        using var client = await unavailable.InitializeAsync();
        using var scope = unavailable.Services.CreateScope();
        Assert.IsType<BizConnect.CommunityEvent.API.Integration.AiEventPlanningClient>(scope.ServiceProvider.GetRequiredService<IAiEventPlanningClient>());
        using var response = await client.PostAsJsonAsync(Route(unavailable, "proposals"), new EventPlanningRequest("Private goal"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        await EmptyDatabase(unavailable);
        var ai = new Ai();
        await using var host = new ContentTestHost(planning: ai);
        using var fakeClient = await host.InitializeAsync();
        foreach (var error in new Exception[] { new TimeoutException("provider-secret"), new OperationCanceledException("provider-secret"), new ExternalDependencyUnavailableException() })
        {
            ai.Error = error;
            using var failed = await fakeClient.PostAsJsonAsync(Route(host, "proposals"), new EventPlanningRequest("Private goal"));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
            var body = await failed.Content.ReadAsStringAsync();
            Assert.DoesNotContain("provider-secret", body);
            Assert.DoesNotContain("Private goal", body);
            Assert.DoesNotContain("stackTrace", body);
        }
        Assert.Equal(3, ai.Calls);
        await EmptyDatabase(host);
    }

    [Fact]
    public async Task ProposalContractRoundTripsAndInvalidOutputIsRejected()
    {
        var ai = new Ai();
        await using var host = new ContentTestHost(planning: ai);
        using var client = await host.InitializeAsync();
        using var response = await client.PostAsJsonAsync(Route(host, "proposals"), new EventPlanningRequest("Goal"));
        var json = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(json);
        Assert.Equal(new[] { "agenda", "checklist", "description", "risks", "targetAudience", "title", "topics" },
            document.RootElement.EnumerateObject().Select(p => p.Name).Order());
        var value = JsonSerializer.Deserialize<EventPlanProposal>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(Proposal.Title, value.Title);
        Assert.Equal(Proposal.Description, value.Description);
        Assert.Equal(Proposal.Topics, value.Topics);
        Assert.Equal(Proposal.Agenda, value.Agenda);
        Assert.Equal(Proposal.TargetAudience, value.TargetAudience);
        Assert.Equal(Proposal.Checklist, value.Checklist);
        Assert.Equal(Proposal.Risks, value.Risks);
        foreach (var invalid in new[] { Proposal with { Topics = null! }, Proposal with { Title = new string('x', 251) },
            Proposal with { Agenda = Enumerable.Repeat(new EventPlanAgendaItem("x"), 51).ToArray() } })
        {
            ai.Result = invalid;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync(Route(host, "proposals"), new EventPlanningRequest("Goal"))).StatusCode);
        }
        var calls = ai.Calls;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Route(host, "proposals"), new EventPlanningRequest("Goal", ExpectedAttendees: -1))).StatusCode);
        Assert.Equal(calls, ai.Calls);
        await EmptyDatabase(host);
    }

    [Fact]
    public async Task ExplicitEditedConfirmationDispatchesOnceAndPersistsTrustedCreatorAndSchedule()
    {
        var ai = new Ai();
        await using var host = new ContentTestHost(planning: ai);
        using var identity = await host.InitializeAsync();
        var calls = new CqrsDispatchTests.Calls();
        await using var instrumented = host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(calls);
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(CqrsDispatchTests.DispatchProbe<,>));
        }));
        using var client = instrumented.CreateClient();
        client.DefaultRequestHeaders.Authorization = identity.DefaultRequestHeaders.Authorization;
        using var response = await client.PostAsJsonAsync(Route(host, "confirm"), new
        {
            @event = Configuration,
            accountId = Guid.NewGuid(),
            tenantId = Guid.NewGuid(),
            topics = Proposal.Topics,
            checklist = Proposal.Checklist,
            risks = Proposal.Risks,
            targetAudience = Proposal.TargetAudience
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(nameof(ConfirmEventPlanProposalCommand), Assert.Single(calls.Names));
        var result = (await response.Content.ReadFromJsonAsync<EventDto>())!;
        Assert.Equal(host.Account, result.CreatedByAccountId);
        Assert.Equal(host.Tenant, result.TenantId);
        Assert.Equal(Configuration.Title, result.Title);
        Assert.Equal(Configuration.Description, result.Description);
        Assert.Equal(25, result.Capacity);
        Assert.Equal("DRAFT", result.Status);
        Assert.True(result.PaymentRequired);
        Assert.Equal("Reviewed agenda", Assert.Single(result.Schedule).Title);
        Assert.NotNull(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(response.Headers.Location)).StatusCode);
        await using var db = host.NewDb();
        var persisted = Assert.Single(await db.Events.Include(e => e.Schedule).ToListAsync());
        Assert.Equal(result.EventId, persisted.EventId);
        Assert.Single(persisted.Schedule);
        Assert.Empty(await db.EventRegistrations.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        Assert.Empty(await db.InboxMessages.ToListAsync());
        Assert.Equal(0, ai.Calls);
    }

    [Fact]
    public async Task InvalidConfirmationAndDatabaseFailureLeaveNoPartialAggregate()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        foreach (var invalid in new[] { Configuration with { Capacity = 0 }, Configuration with { EndsAt = Start },
            Configuration with { Schedule = [new("Outside", Start.AddHours(-1), Start.AddHours(1))] } })
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(Route(host, "confirm"), new ConfirmEventPlanProposalRequest(invalid))).StatusCode);
        await EmptyDatabase(host);
        host.Sql.FailAfterInsertTable = "event_schedule_items";
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.PostAsJsonAsync(Route(host, "confirm"), new ConfirmEventPlanProposalRequest(Configuration))).StatusCode);
        host.Sql.FailAfterInsertTable = null;
        Assert.Contains(host.Sql.Commands, x => x.Contains("INSERT INTO \"events\""));
        Assert.Contains(host.Sql.Commands, x => x.Contains("INSERT INTO \"event_schedule_items\""));
        await EmptyDatabase(host);
    }

    [Fact]
    public async Task ConfirmAuthorizationAndTargetedPublicationRemainFailClosed()
    {
        var ai = new Ai();
        await using var host = new ContentTestHost(planning: ai);
        using var admin = await host.InitializeAsync();
        using var noManage = host.Client("CUSTOM", scope: "TENANT", planningPermissions: true);
        using var noPlan = host.Client("CUSTOM", scope: "TENANT", eventPermissions: true);
        using var unit = host.Client("CUSTOM", scope: "UNIT", unit: Guid.NewGuid(), planningPermissions: true, eventPermissions: true);
        using var wrong = host.Client(tenant: Guid.NewGuid());
        using var anon = host.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsJsonAsync(Route(host, "confirm"), new ConfirmEventPlanProposalRequest(Configuration))).StatusCode);
        foreach (var client in new[] { noManage, noPlan, unit, wrong })
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(Route(host, "confirm"), new ConfirmEventPlanProposalRequest(Configuration))).StatusCode);
        await EmptyDatabase(host);
        using var staff = host.Client("CUSTOM", scope: "TENANT", planningPermissions: true, eventPermissions: true);
        using var response = await staff.PostAsJsonAsync(Route(host, "confirm"), new ConfirmEventPlanProposalRequest(Configuration with { Visibility = "TARGETED" }));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<EventDto>())!;
        Assert.Equal("DRAFT", result.Status);
        foreach (var op in new[] { "publish", "open" })
            Assert.Equal(HttpStatusCode.Conflict, (await staff.PostAsJsonAsync($"/api/tenants/{host.Tenant}/events/{result.EventId}/{op}", new EventVersionRequest(result.Version))).StatusCode);
        Assert.Equal(0, ai.Calls);
        await using var db = host.NewDb();
        Assert.Equal("DRAFT", (await db.Events.SingleAsync()).Status);
        Assert.Empty(await db.EventRegistrations.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
    }

    [Fact]
    public async Task PlanningApiAddsNoPersistenceOrCrossDatabaseRelationships()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        await using var db = host.NewDb();
        var entities = db.Model.GetEntityTypes().ToArray();
        Assert.Equal(24, entities.Length);
        Assert.Equal(23, entities.Sum(e => e.GetForeignKeys().Count()));
        Assert.DoesNotContain(entities, e => e.Name.Contains("Proposal") || e.Name.Contains("Planning"));
        Assert.All(entities.SelectMany(e => e.GetForeignKeys()), fk => Assert.Contains(fk.PrincipalEntityType, entities));
        using var api = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        var paths = api.RootElement.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/tenants/{tenantId}/event-planning/proposals").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty("/api/tenants/{tenantId}/event-planning/confirm").TryGetProperty("post", out _));
        var request = api.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("EventPlanningRequest").GetProperty("properties");
        Assert.Equal(new[] { "constraints", "expectedAttendees", "format", "goal", "preferredEndsAt", "preferredStartsAt" }, request.EnumerateObject().Select(p => p.Name).Order());
        Assert.DoesNotContain(host.Sql.Commands, sql => new[] { "ai_db", "company_membership_db", "billing_payment_db", "iam_db", "platform_tenant_db", "b2b_networking_db" }.Any(sql.Contains));
    }

    private static async Task EmptyDatabase(ContentTestHost host)
    {
        await using var db = host.NewDb();
        Assert.Empty(await db.Events.ToListAsync());
        Assert.Empty(await db.EventScheduleItems.ToListAsync());
        Assert.Empty(await db.EventRegistrations.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        Assert.Empty(await db.InboxMessages.ToListAsync());
    }
    private sealed class Ai : IAiEventPlanningClient
    {
        public int Calls;
        public EventPlanningContext? Context;
        public CancellationToken Token;
        public Exception? Error;
        public EventPlanProposal Result = Proposal;
        public Task<EventPlanProposal> ProposeAsync(EventPlanningContext context, CancellationToken cancellationToken)
        {
            Calls++; Context = context; Token = cancellationToken;
            if (Error is not null) throw Error;
            return Task.FromResult(Result);
        }
    }
    private sealed class OutsideTransaction(CommunityEventDbContext db, Ai inner) : IAiEventPlanningClient
    {
        public Task<EventPlanProposal> ProposeAsync(EventPlanningContext context, CancellationToken cancellationToken)
        {
            Assert.Null(db.Database.CurrentTransaction);
            return inner.ProposeAsync(context, cancellationToken);
        }
    }
}
