using System.Security.Claims;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.EventPlanning;
using BizConnect.CommunityEvent.Application.EventPlanning.Commands.RequestEventPlanProposal;
using BizConnect.CommunityEvent.Application.EventPlanning.Commands.ConfirmEventPlanProposal;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.External;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class EventPlanningTests
{
    private static readonly Guid Tenant = Guid.NewGuid(), Account = Guid.NewGuid();
    private static readonly DateTimeOffset Start = DateTimeOffset.UtcNow.AddDays(2);
    private static EventConfiguration Configuration => new("Edited title", Start, Start.AddHours(2), "PUBLIC",
        Description: "Human description", Schedule: [new("Reviewed agenda", Start, Start.AddHours(1))]);
    private static EventPlanProposal Proposal => new("Proposal", "Description", ["Topic"], [new("Agenda")], ["Audience"], ["Checklist"], ["Risk"]);
    private static ICurrentActor Actor(string role = "ASSOCIATION_ADMIN", string scope = "TENANT", params string[] permissions) =>
        new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("sub", Account.ToString()), new Claim("tenant_id", Tenant.ToString()),
            new Claim("role", role), new Claim("scope_type", scope)
        }.Concat(permissions.Select(p => new Claim("permission", p))), "test")));
    private static RequestEventPlanProposalCommandHandler Generate(ICurrentActor actor, Ai ai) => new(new CommunityAccessAuthorizer(actor), ai);
    private static ConfirmEventPlanProposalCommandHandler Confirm(ICurrentActor actor, Store store) =>
        new(new CommunityAccessAuthorizer(actor), new EventDraftCreator(store,
            new EventAccess(actor, new CommunityAccessAuthorizer(actor), new UnavailableEventBoundary()), actor, TimeProvider.System));

    [Fact]
    public async Task GenerateAuthorizesTenantAndPermissionBeforeDependency()
    {
        var ai = new Ai();
        var command = new RequestEventPlanProposalCommand(Tenant, new("Goal"));
        await Generate(Actor(), ai).Handle(command, default);
        await Generate(Actor("CUSTOM", "TENANT", CommunityPermissions.EVENT_AI_PLAN), ai).Handle(command, default);
        foreach (var actor in new[] { Actor("CUSTOM"), Actor("CUSTOM", "UNIT", CommunityPermissions.EVENT_AI_PLAN), Actor("BUSINESS_OWNER") })
            await Assert.ThrowsAsync<ForbiddenException>(() => Generate(actor, ai).Handle(command, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => Generate(Actor(), ai).Handle(command with { Tenant = Guid.NewGuid() }, default));
        Assert.Equal(2, ai.Calls);
    }

    [Fact]
    public async Task InvalidPlanningInputNeverCallsAi()
    {
        var ai = new Ai();
        foreach (var input in new EventPlanningRequest[] { new(" "), new(new string('a', 2001)), new("Goal", ExpectedAttendees: 0),
            new("Goal", PreferredStartsAt: Start), new("Goal", PreferredStartsAt: Start, PreferredEndsAt: Start),
            new("Goal", Constraints: Enumerable.Repeat("x", 21).ToArray()), new("Goal", Constraints: [null!]),
            new("Goal", Format: new string('f', 101)) })
            await Assert.ThrowsAsync<ArgumentException>(() => Generate(Actor(), ai).Handle(new(Tenant, input), default));
        Assert.Equal(0, ai.Calls);
    }

    [Fact]
    public void ContextIsNormalizedBoundedAndContainsOnlyAllowlistedData()
    {
        var input = new EventPlanningRequest(" Goal ", " Workshop ", Start, Start.AddHours(1), 20, [" Constraint "]);
        var context = EventPlanningValidation.BuildContext(Tenant, input);
        Assert.Equal(Tenant, context.TenantId);
        Assert.Equal("Goal", context.Input.Goal);
        Assert.Equal("Workshop", context.Input.Format);
        Assert.Equal(["Constraint"], context.Input.Constraints);
        Assert.Equal(TimeSpan.Zero, context.Input.PreferredStartsAt!.Value.Offset);
        Assert.Equal(new[] { "Input", "TenantId" }, typeof(EventPlanningContext).GetProperties().Select(p => p.Name).Order());
        Assert.Equal(new[] { "Constraints", "ExpectedAttendees", "Format", "Goal", "PreferredEndsAt", "PreferredStartsAt" },
            typeof(EventPlanningRequest).GetProperties().Select(p => p.Name).Order());
        foreach (var value in new object[] { input, context, Proposal, Proposal.Agenda[0], new RequestEventPlanProposalCommand(Tenant, input),
            new ConfirmEventPlanProposalRequest(Configuration), new ConfirmEventPlanProposalCommand(Tenant, new(Configuration)) })
            Assert.Contains("[REDACTED]", value.ToString());
    }

    [Fact]
    public void AiProposalRejectsMalformedAndOversizedOutputWithoutTruncating()
    {
        var valid = Proposal;
        Assert.Same(valid, EventPlanningValidation.ValidateProposal(valid));
        foreach (var proposal in new[] { null!, Proposal with { Title = "" }, Proposal with { Title = new string('x', 251) },
            Proposal with { Description = new string('x', 10001) }, Proposal with { Topics = null! },
            Proposal with { Topics = Enumerable.Repeat("topic", 21).ToArray() },
            Proposal with { Checklist = [new string('x', 1001)] }, Proposal with { Risks = [null!] },
            Proposal with { Agenda = [null!] }, Proposal with { Agenda = [new("Agenda", StartsAt: Start)] },
            Proposal with { Agenda = [new("Agenda", StartsAt: Start, EndsAt: Start)] } })
            Assert.Throws<ExternalDependencyUnavailableException>(() => EventPlanningValidation.ValidateProposal(proposal));
    }

    [Fact]
    public async Task DependencyFailureIsSanitizedAndCallerCancellationPropagatesWithoutRetry()
    {
        var context = EventPlanningValidation.BuildContext(Tenant, new("Goal"));
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => new UnavailableAiEventPlanningClient().ProposeAsync(context, default));
        foreach (var error in new Exception[] { new TimeoutException("provider-secret"), new OperationCanceledException("provider-secret"),
            new ExternalDependencyUnavailableException() })
        {
            var ai = new Ai { Error = error };
            var result = await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => Generate(Actor(), ai).Handle(new(Tenant, new("Goal")), default));
            Assert.DoesNotContain("provider-secret", result.ToString());
            Assert.Equal(1, ai.Calls);
        }
        using var source = new CancellationTokenSource();
        var cancelled = new Ai { OnCall = () => source.Cancel(), Error = new OperationCanceledException(source.Token) };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Generate(Actor(), cancelled).Handle(new(Tenant, new("Goal")), source.Token));
        Assert.Equal(source.Token, cancelled.Token);
        Assert.Equal(1, cancelled.Calls);
    }

    [Fact]
    public async Task ConfirmReusesCanonicalRulesAndCreatesOneDraftWithSchedule()
    {
        var store = new Store();
        var handler = Confirm(Actor(), store);
        var config = Configuration;
        foreach (var invalid in new[] { config with { Capacity = 0 }, config with { EndsAt = Start },
            config with { RegistrationClosesAt = Start.AddMinutes(1) }, config with { Visibility = "AI_APPROVED" },
            config with { Schedule = [new("Outside", Start.AddMinutes(-1), Start.AddMinutes(10))] } })
            await Assert.ThrowsAsync<ArgumentException>(() => handler.Handle(new(Tenant, new(invalid)), default));
        Assert.Empty(store.Events);
        using var source = new CancellationTokenSource();
        var result = await handler.Handle(new(Tenant, new(config)), source.Token);
        Assert.Equal("DRAFT", result.Status);
        Assert.Equal(Account, result.CreatedByAccountId);
        Assert.Single(result.Schedule);
        Assert.Single(store.Events);
        Assert.Equal(source.Token, store.Token);
    }

    [Fact]
    public async Task AdvisoryFieldsNeverBecomeCanonicalPersistence()
    {
        var store = new Store();
        var json = JsonSerializer.Serialize(new
        {
            Event = Configuration,
            Topics = Proposal.Topics,
            Risks = Proposal.Risks,
            TargetAudience = Proposal.TargetAudience,
            Checklist = Proposal.Checklist,
            ExpectedAttendees = 900
        });
        var request = JsonSerializer.Deserialize<ConfirmEventPlanProposalRequest>(json)!;
        var result = await Confirm(Actor(), store).Handle(new(Tenant, request), default);
        Assert.Equal("Human description", result.Description);
        Assert.Equal("PUBLIC", result.Visibility);
        Assert.Null(result.Capacity);
        Assert.Equal("Event", Assert.Single(typeof(ConfirmEventPlanProposalRequest).GetProperties()).Name);
        Assert.DoesNotContain(typeof(Event).GetProperties(), p => p.Name is "Topics" or "Risks" or "TargetAudience" or "Checklist");
    }

    [Fact]
    public async Task ConfirmRequiresBothPermissionsAndTargetedDraftStillCannotPublish()
    {
        var store = new Store();
        var command = new ConfirmEventPlanProposalCommand(Tenant, new(Configuration with { Visibility = "TARGETED" }));
        foreach (var actor in new[] { Actor("CUSTOM", "TENANT", CommunityPermissions.EVENT_AI_PLAN),
            Actor("CUSTOM", "TENANT", CommunityPermissions.EVENT_MANAGE),
            Actor("CUSTOM", "UNIT", CommunityPermissions.EVENT_AI_PLAN, CommunityPermissions.EVENT_MANAGE) })
            await Assert.ThrowsAsync<ForbiddenException>(() => Confirm(actor, store).Handle(command, default));
        await Assert.ThrowsAsync<ForbiddenException>(() => Confirm(Actor(), store).Handle(command with { Tenant = Guid.NewGuid() }, default));
        Assert.Empty(store.Events);
        await Confirm(Actor("CUSTOM", "TENANT", CommunityPermissions.EVENT_AI_PLAN, CommunityPermissions.EVENT_MANAGE), store).Handle(command, default);
        var created = Assert.Single(store.Events);
        Assert.Equal("DRAFT", created.Status);
        Assert.Throws<EventStateException>(() => created.Transition("publish", Start));
        Assert.Throws<EventStateException>(() => created.Transition("open", Start));
    }

    private sealed class Ai : IAiEventPlanningClient
    {
        public int Calls;
        public Exception? Error;
        public Action? OnCall;
        public CancellationToken Token;
        public Task<EventPlanProposal> ProposeAsync(EventPlanningContext context, CancellationToken cancellationToken)
        {
            Calls++; Token = cancellationToken; OnCall?.Invoke();
            if (Error is not null) throw Error;
            return Task.FromResult(Proposal);
        }
    }
    private sealed class Store : IEventRepository
    {
        public List<Event> Events { get; } = [];
        public CancellationToken Token;
        public Task CreateAsync(Event e, CancellationToken ct) { Token = ct; Events.Add(e); return Task.CompletedTask; }
        public void MarkEventChanged(Event e) => throw new NotSupportedException();
        public Task<Event?> FindAsync(Guid tenant, Guid id, CancellationToken ct) => throw new NotSupportedException();
        public Task<T> WithLockedAsync<T>(Guid tenant, Guid id, Func<Event, Task<T>> action, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<EventSummary>> ListAsync(Guid tenant, PageRequest page, EventParticipantContext? participant, CancellationToken ct) => throw new NotSupportedException();
        public Task<EventRegistration?> RegistrationAsync(Guid eventId, Guid account, CancellationToken ct) => throw new NotSupportedException();
        public Task<EventRegistration?> RegistrationByIdAsync(Guid eventId, Guid registration, CancellationToken ct) => throw new NotSupportedException();
        public Task<long> OccupiedAsync(Guid eventId, CancellationToken ct) => throw new NotSupportedException();
        public void AddRegistration(EventRegistration registration) => throw new NotSupportedException();
        public Task<PageResult<EventRegistrationDto>> RegistrationsAsync(Guid eventId, PageRequest page, string? status, CancellationToken ct) => throw new NotSupportedException();
        public Task<InboxMessage?> FindInboxAsync(Guid messageId, CancellationToken ct) => throw new NotSupportedException();
        public void AddInbox(InboxMessage message) => throw new NotSupportedException();
    }
}
