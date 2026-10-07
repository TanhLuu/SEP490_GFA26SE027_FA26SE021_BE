using System.Net;
using System.Net.Http.Json;
using BizConnect.CommunityEvent.API.Controllers;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeeInvoiceCreated;
using BizConnect.CommunityEvent.Application.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Application.Voting.Commands.OpenVotingSession;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class RemainingCqrsDispatchTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 7, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void AllBusinessControllersUseSenderAndHandlersHaveNoNestedMediatorOrHandlerDependencies()
    {
        foreach (var type in new[] { typeof(VotingSessionsController), typeof(EventsController), typeof(CheckInController),
            typeof(ArticlesController), typeof(ContentCategoriesController), typeof(ContentFeedController), typeof(SurveysController), typeof(EventPlanningController) })
            Assert.Equal(typeof(ISender), Assert.Single(Assert.Single(type.GetConstructors()).GetParameters()).ParameterType);
        var assembly = typeof(OpenVotingSessionCommand).Assembly;
        Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a =>
            a.Name!.Contains("AspNetCore") || a.Name.Contains("EntityFrameworkCore") || a.Name.EndsWith(".API") || a.Name.EndsWith(".Infrastructure"));
        static bool IsHandler(Type t) => t.IsGenericType && (t.GetGenericTypeDefinition() == typeof(IRequestHandler<,>) ||
            t.GetGenericTypeDefinition() == typeof(IRequestHandler<>));
        var handlers = assembly.GetTypes().Where(t => !t.IsAbstract && t.GetInterfaces().Any(IsHandler)).ToArray();
        Assert.Equal(65, handlers.Length);
        foreach (var type in handlers)
        {
            var contract = Assert.Single(type.GetInterfaces(), IsHandler);
            var request = contract.GenericTypeArguments[0];
            Assert.Equal(assembly, request.Assembly);
            Assert.True(request.Namespace!.Contains(".Commands.") || request.Namespace.Contains(".Queries."));
            foreach (var p in Assert.Single(type.GetConstructors()).GetParameters())
            {
                Assert.False(typeof(ISender).IsAssignableFrom(p.ParameterType));
                Assert.DoesNotContain(p.ParameterType.GetInterfaces(), IsHandler);
                Assert.DoesNotContain("DbContext", p.ParameterType.Name);
            }
        }
        Assert.DoesNotContain(assembly.GetTypes(), t => t.Name is "VotingService" or "EventService" or "CheckInService" or "EventFeeHandler");
        Assert.DoesNotContain(assembly.GetTypes(), t => t.GetInterfaces().Any(i => i.IsGenericType &&
            i.GetGenericTypeDefinition() == typeof(IPipelineBehavior<,>)));
    }

    [Fact]
    public async Task VotingHttpDispatchRetainsSnapshotBallotPrivacyAndReadOnlyResults()
    {
        await using var host = new ContentTestHost(useVotingFake: true);
        using var identity = await host.InitializeAsync();
        var calls = new CqrsDispatchTests.Calls();
        await using var factory = Instrument(host, calls);
        using var admin = Client(factory, identity);
        var route = $"/api/tenants/{host.Tenant}/voting-sessions";
        var draft = await Read<VotingDto>(await admin.PostAsJsonAsync(route, new VotingWriteRequest("Election",
            DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddHours(1), Options: [new("A"), new("B")])));
        Assert.Equal(host.Account, draft.CreatedByAccountId);
        var open = await Read<VotingDto>(await admin.PostAsJsonAsync($"{route}/{draft.VotingSessionId}/open", new VotingEligibilityRequest()));
        using var ownerIdentity = host.Client("BUSINESS_OWNER");
        using var owner = Client(factory, ownerIdentity);
        var castRoute = $"{route}/{open.VotingSessionId}/votes";
        Assert.True((await Read<VoteReceipt>(await owner.PostAsJsonAsync(castRoute, new CastVoteRequest(open.Options[0].VotingOptionId)))).Accepted);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(castRoute, new CastVoteRequest(open.Options[1].VotingOptionId))).StatusCode);
        var participation = await Read<VotingParticipationDto>(await owner.GetAsync($"{route}/{open.VotingSessionId}/participation"));
        Assert.True(participation.HasVoted);
        host.Sql.Commands.Clear();
        var results = await Read<VotingResults>(await admin.GetAsync($"{route}/{open.VotingSessionId}/results"));
        Assert.Equal(1, results.TotalEligible);
        Assert.Equal(1, results.TotalVotesCast);
        Assert.DoesNotContain(host.Sql.Commands, sql => sql.StartsWith("INSERT") || sql.StartsWith("UPDATE") || sql.StartsWith("DELETE"));
        await using (var db = host.NewDb())
        {
            Assert.Single(await db.VoteEligibilities.ToListAsync());
            Assert.True((await db.VoteParticipations.SingleAsync()).HasVoted);
            Assert.Single(await db.Ballots.ToListAsync());
            db.ContentCategories.Add(ContentCategory.Create(host.Tenant, "Pending unrelated write", null, DateTimeOffset.UtcNow));
            var repository = new VotingRepository(db);
            await repository.WithReadLockAsync(host.Tenant, open.VotingSessionId, s => repository.ResultsAsync(s, default), default);
            await using var check = host.NewDb();
            Assert.Empty(await check.ContentCategories.ToListAsync());
        }
        Assert.Equal(new[] { "CreateVotingSessionCommand", "OpenVotingSessionCommand", "CastVoteCommand", "CastVoteCommand",
            "GetVotingParticipationQuery", "GetVotingResultsQuery" }, calls.Names);
        Assert.All(calls.Tokens, t => Assert.True(t.CanBeCanceled));
    }

    [Fact]
    public async Task PaidRegistrationThroughMediatorRollsBackOutboxAndKeepsPendingSeat()
    {
        await using var host = new ContentTestHost(useEventFake: true);
        using var identity = await host.InitializeAsync();
        var calls = new CqrsDispatchTests.Calls();
        await using var factory = Instrument(host, calls);
        using var admin = Client(factory, identity);
        var e = await OpenEvent(host, admin, true);
        using var ownerIdentity = host.Client("BUSINESS_OWNER");
        using var owner = Client(factory, ownerIdentity);
        var route = EventRoute(host, e.EventId) + "/registrations";
        host.Sql.FailAfterOutboxInsert = true;
        Assert.Equal(HttpStatusCode.InternalServerError, (await owner.PostAsync(route, null)).StatusCode);
        await using (var db = host.NewDb())
        {
            Assert.Empty(await db.EventRegistrations.ToListAsync());
            Assert.Empty(await db.OutboxMessages.ToListAsync());
        }
        host.Sql.FailAfterOutboxInsert = false;
        var registration = await Read<EventRegistrationDto>(await owner.PostAsync(route, null));
        Assert.Equal("PENDING_PAYMENT", registration.Status);
        Assert.Null(registration.BillingInvoiceId);
        using var otherIdentity = host.Client("BUSINESS_OWNER", account: Guid.NewGuid());
        using var other = Client(factory, otherIdentity);
        Assert.Equal("WAITLISTED", (await Read<EventRegistrationDto>(await other.PostAsync(route, null))).Status);
        await using (var db = host.NewDb())
        {
            Assert.Equal(2, await db.EventRegistrations.CountAsync());
            Assert.Equal("EventFeeInvoiceRequested", (await db.OutboxMessages.SingleAsync()).EventType);
        }
        Assert.Equal(new[] { "CreateEventCommand", "PublishEventCommand", "OpenEventCommand",
            "RegisterForEventCommand", "RegisterForEventCommand", "RegisterForEventCommand" }, calls.Names);
    }

    [Fact]
    public async Task TrustedBillingCommandsDispatchWithInboxAtomicityAndSeparateInvoiceFromPayment()
    {
        await using var host = new ContentTestHost(useEventFake: true);
        using var identity = await host.InitializeAsync();
        var calls = new CqrsDispatchTests.Calls();
        await using var factory = Instrument(host, calls);
        using var admin = Client(factory, identity);
        var e = await OpenEvent(host, admin, true);
        using var ownerIdentity = host.Client("BUSINESS_OWNER");
        using var owner = Client(factory, ownerIdentity);
        var registration = await Read<EventRegistrationDto>(await owner.PostAsync(EventRoute(host, e.EventId) + "/registrations", null));
        var notice = new EventFeeNotice(Guid.NewGuid(), "EventFeeInvoiceCreated", 1, host.Tenant, e.EventId,
            registration.RegistrationId, host.Account, host.Company, Guid.NewGuid(), DateTimeOffset.UtcNow);
        using var cancellation = new CancellationTokenSource();
        async Task Send(IRequest command)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, cancellation.Token);
        }
        await Send(new HandleEventFeeInvoiceCreatedCommand(notice));
        await using (var db = host.NewDb())
        {
            var saved = await db.EventRegistrations.SingleAsync();
            Assert.Equal("PENDING_PAYMENT", saved.Status);
            Assert.Equal(notice.BillingInvoiceId, saved.BillingInvoiceId);
        }
        var verified = notice with { IntegrationEventId = Guid.NewGuid(), Kind = "EventFeePaymentVerified" };
        host.Sql.FailAfterInsertTable = "inbox_messages";
        await Assert.ThrowsAsync<DbUpdateException>(() => Send(new HandleEventFeePaymentVerifiedCommand(verified)));
        await using (var db = host.NewDb())
        {
            Assert.Equal("PENDING_PAYMENT", (await db.EventRegistrations.SingleAsync()).Status);
            Assert.Single(await db.InboxMessages.ToListAsync());
        }
        host.Sql.FailAfterInsertTable = null;
        await Send(new HandleEventFeePaymentVerifiedCommand(verified));
        await Send(new HandleEventFeePaymentVerifiedCommand(verified));
        await using (var db = host.NewDb())
        {
            Assert.Equal("CONFIRMED", (await db.EventRegistrations.SingleAsync()).Status);
            Assert.Equal(2, await db.InboxMessages.CountAsync());
        }
        Assert.Equal(new[] { "HandleEventFeeInvoiceCreatedCommand", "HandleEventFeePaymentVerifiedCommand",
            "HandleEventFeePaymentVerifiedCommand", "HandleEventFeePaymentVerifiedCommand" }, calls.Names.Skip(4));
        Assert.All(calls.Tokens.Skip(4), token => Assert.Equal(cancellation.Token, token));
    }

    [Fact]
    public async Task QrDispatchKeepsHashOnlyTokenAndSingleAttendanceAcrossManualRetry()
    {
        var clock = new Clock();
        await using var host = new ContentTestHost(useEventFake: true, clock: clock);
        using var identity = await host.InitializeAsync();
        var calls = new CqrsDispatchTests.Calls();
        await using var factory = Instrument(host, calls);
        using var admin = Client(factory, identity);
        var (e, registration) = await Seed(host, clock);
        using var ownerIdentity = host.Client("BUSINESS_OWNER");
        using var owner = Client(factory, ownerIdentity);
        var route = EventRoute(host, e.EventId);
        var issued = await owner.PostAsync(route + "/registrations/me/checkin-token", null);
        Assert.True(issued.Headers.CacheControl!.NoStore);
        var token = await Read<TokenReceipt>(issued);
        var first = await Read<CheckInReceipt>(await owner.PostAsJsonAsync(route + "/check-in/qr", new QrRequest(token.Token)));
        Assert.False(first.Duplicate);
        var retry = await Read<CheckInReceipt>(await admin.PostAsync(route + $"/registrations/{registration.RegistrationId}/check-in/manual", null));
        Assert.True(retry.Duplicate);
        Assert.Equal(first.CheckedInAt, retry.CheckedInAt);
        await using var db = host.NewDb();
        Assert.Equal(CheckInSecrets.Hash(token.Token), (await db.CheckInTokens.SingleAsync()).TokenHash);
        Assert.Equal("QR", (await db.Attendances.SingleAsync()).Method);
        Assert.Equal(new[] { "IssueCheckInTokenCommand", "QrCheckInCommand", "ManualCheckInCommand" }, calls.Names);
    }

    [Fact]
    public async Task OfflineDispatchKeepsOperationAndAttendanceAtomicIdempotentAndLatePolicy()
    {
        var clock = new Clock();
        await using var host = new ContentTestHost(useEventFake: true, clock: clock);
        using var identity = await host.InitializeAsync();
        var calls = new CqrsDispatchTests.Calls();
        await using var factory = Instrument(host, calls);
        using var admin = Client(factory, identity);
        var (e, registration) = await Seed(host, clock);
        var route = EventRoute(host, e.EventId) + "/check-in/offline-sync";
        var request = new OfflineRequest(Guid.NewGuid(), registration.RegistrationId, "desk", clock.Now);
        host.Sql.FailAfterInsertTable = "offline_checkin_operations";
        Assert.Equal(HttpStatusCode.InternalServerError, (await admin.PostAsJsonAsync(route, request)).StatusCode);
        await using (var db = host.NewDb())
        {
            Assert.Empty(await db.Attendances.ToListAsync());
            Assert.Empty(await db.OfflineCheckInOperations.ToListAsync());
        }
        host.Sql.FailAfterInsertTable = null;
        var receipt = await Read<OfflineReceipt>(await admin.PostAsJsonAsync(route, request));
        Assert.Equal("ACCEPTED", receipt.Result);
        Assert.Equal(receipt, await Read<OfflineReceipt>(await admin.PostAsJsonAsync(route, request)));
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(route, request with { DeviceId = "other" })).StatusCode);
        clock.Now = e.EndsAt.AddSeconds(1);
        Assert.Equal(receipt, await Read<OfflineReceipt>(await admin.PostAsJsonAsync(route, request)));
        Assert.Equal("REJECTED", (await Read<OfflineReceipt>(await admin.PostAsJsonAsync(route, request with { ClientOperationId = Guid.NewGuid() }))).Result);
        await using var check = host.NewDb();
        Assert.Single(await check.Attendances.ToListAsync());
        Assert.Equal(2, await check.OfflineCheckInOperations.CountAsync());
        Assert.Equal(6, calls.Names.Count);
        Assert.All(calls.Names, name => Assert.Equal("SyncOfflineCheckInCommand", name));
    }

    private static string EventRoute(ContentTestHost host, Guid id) => $"/api/tenants/{host.Tenant}/events/{id}";
    private static async Task<T> Read<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
    private static async Task<EventDto> OpenEvent(ContentTestHost host, HttpClient admin, bool paid)
    {
        var e = await Read<EventDto>(await admin.PostAsJsonAsync($"/api/tenants/{host.Tenant}/events",
            new EventConfiguration("Conference", DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow.AddDays(1).AddHours(2), "PUBLIC", paid, 1)));
        e = await Read<EventDto>(await admin.PostAsJsonAsync(EventRoute(host, e.EventId) + "/publish", new EventVersionRequest(e.Version)));
        return await Read<EventDto>(await admin.PostAsJsonAsync(EventRoute(host, e.EventId) + "/open", new EventVersionRequest(e.Version)));
    }
    private static async Task<(Event, EventRegistration)> Seed(ContentTestHost host, Clock clock)
    {
        var e = Event.Create(host.Tenant, host.Account, new("Event", clock.Now, clock.Now.AddHours(2), "PUBLIC", false), clock.Now.AddHours(-1));
        e.Transition("publish", clock.Now.AddHours(-1)); e.Transition("open", clock.Now.AddHours(-1));
        var registration = EventRegistration.Create(e, host.Account, host.Company, null, 0, clock.Now.AddHours(-1));
        await using var db = host.NewDb();
        db.Events.Add(e); db.EventRegistrations.Add(registration); await db.SaveChangesAsync();
        return (e, registration);
    }
    private static WebApplicationFactory<Program> Instrument(ContentTestHost host, CqrsDispatchTests.Calls calls) =>
        host.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(calls);
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(CqrsDispatchTests.DispatchProbe<,>));
            services.AddScoped<IVotingEligibilityProvider>(p => new OutsideTransactionBoundary(p.GetRequiredService<CommunityEventDbContext>(), host));
            services.AddScoped<IEventParticipantBoundary>(p => new OutsideTransactionBoundary(p.GetRequiredService<CommunityEventDbContext>(), host));
            services.AddScoped<IEventFeeConfigurationBoundary>(p => new OutsideTransactionBoundary(p.GetRequiredService<CommunityEventDbContext>(), host));
        }));
    private static HttpClient Client(WebApplicationFactory<Program> factory, HttpClient identity)
    {
        var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = identity.DefaultRequestHeaders.Authorization; return client;
    }
    private sealed class OutsideTransactionBoundary(CommunityEventDbContext db, ContentTestHost host) :
        IVotingEligibilityProvider, IEventParticipantBoundary, IEventFeeConfigurationBoundary
    {
        public Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct)
        { Assert.Null(db.Database.CurrentTransaction); return host.Voting.ResolveEligibleMembershipsAsync(tenantId, request, ct); }
        public Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
        { Assert.Null(db.Database.CurrentTransaction); return host.EventBoundary.ResolveAsync(tenantId, accountId, companyId, ct); }
        public Task<bool> HasValidConfigurationAsync(Guid tenantId, Guid eventId, CancellationToken ct)
        { Assert.Null(db.Database.CurrentTransaction); return host.EventBoundary.HasValidConfigurationAsync(tenantId, eventId, ct); }
    }
}

