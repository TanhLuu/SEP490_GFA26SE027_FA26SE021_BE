using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CreateMeeting;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.CreateMeeting;

/// <summary>
/// A meeting can be proposed only on a connected pair by a company owner; the counterpart representative is
/// invited automatically, participants are verified, tenant context must belong to the connection, and one
/// meeting allowance is consumed. A client request id replays the first meeting and rejects changed payloads.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateMeetingCommandHandlerTests
{
    private readonly NetworkWorld _w = new();
    private readonly Guid _tenant = Guid.NewGuid();

    private sealed class Representatives(IEnumerable<CompanyRepresentative> people) : ICompanyRepresentativeDirectory
    {
        private readonly CompanyRepresentative[] _people = people.ToArray();
        public Task<IReadOnlyList<CompanyRepresentative>> GetAsync(Guid company, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CompanyRepresentative>>(_people.Where(p => p.CompanyId == company).Distinct().ToList());
    }

    private Task<MeetingView> Create(Guid connectionId, Guid? tenant = null, Guid? requestId = null,
        string title = "Họp giao thương", string type = "ONLINE", string? location = null,
        string? url = "https://meet.com/xyz", DateTimeOffset? start = null, DateTimeOffset? end = null,
        Guid? company = null, IEnumerable<CompanyRepresentative>? reps = null, bool represents = true, bool omitTenant = false)
    {
        var actorCompany = company ?? _w.A;
        var meetings = new MeetingActions(_w.Meetings, _w.Work, new Representation(represents), _w.Actor, _w.Clock, _w.Outbox, _w.Benefits.Gate);
        var directory = new Representatives(reps ?? [new(_w.B, Guid.NewGuid(), "Đại diện B")]);
        return new CreateMeetingCommandHandler(_w.Meetings, _w.Work, _w.Actor, _w.Clock, _w.Benefits.Gate, meetings, directory)
            .Handle(new CreateMeetingCommand(actorCompany, connectionId, title, null, type, location, url,
                start ?? TestData.T0.AddDays(1), end ?? TestData.T0.AddDays(1).AddHours(1), omitTenant ? null : tenant ?? _tenant, requestId), default);
    }

    private (Guid ConnectionId, Guid RepresentativeAccount) Connected()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        _w.Meetings.Contexts.Add(_tenant);
        return (connection.ConnectionId, Guid.NewGuid());
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ProposesMeetingWithCounterpartRepresentativeAndConsumesAllowance()
    {
        var (connectionId, rep) = Connected();
        var duplicate = new CompanyRepresentative(_w.B, rep, "Đại diện B");

        var view = await Create(connectionId, reps: [duplicate, duplicate]);

        var meeting = Assert.Single(_w.Meetings.Meetings);
        Assert.Equal(("PROPOSED", 0L, _w.Actor.AccountId), (view.Status, view.Version, view.CreatedByAccountId));
        Assert.Equal((TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1)), (meeting.StartsAt, meeting.EndsAt));
        var participants = _w.Meetings.Participants.Where(p => p.MeetingId == meeting.MeetingId).ToList();
        Assert.Equal(2, participants.Count);
        var creator = Assert.Single(participants, p => p.CompanyId == _w.A);
        Assert.Equal((_w.Actor.AccountId, MeetingResponseStatus.ACCEPTED, (DateTimeOffset?)TestData.T0),
            (creator.AccountId, creator.ResponseStatus, creator.RespondedAt));
        var invitee = Assert.Single(participants, p => p.CompanyId == _w.B);
        Assert.Equal((rep, MeetingResponseStatus.PENDING, (DateTimeOffset?)null), (invitee.AccountId, invitee.ResponseStatus, invitee.RespondedAt));
        Assert.Equal("CREATED", Assert.Single(_w.Meetings.History).EventType);
        Assert.Contains("BizConnect.B2BNetworking.MeetingProposed.v1", _w.Outbox.Types);
        var consumed = Assert.Single(_w.Benefits.ConsumeRequests);
        Assert.Equal((_tenant, _w.A, "B2B_MEETING_REQUEST", 1L, $"meeting:{meeting.MeetingId:N}", meeting.MeetingId.ToString("N")),
            (consumed.TenantId, consumed.CompanyId, consumed.BenefitCode, consumed.Quantity, consumed.IdempotencyKey, consumed.SourceReference));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PendingConnectionCannotHostMeeting()
    {
        var connection = _w.Connection(ConnectionStatus.PENDING);
        _w.Meetings.Contexts.Add(_tenant);

        await Expect.Failure(() => Create(connection.ConnectionId), "MEETING_CONNECTED_CONNECTION_REQUIRED", 409);

        Assert.Empty(_w.Meetings.Meetings);
        Assert.Empty(_w.Benefits.ConsumeRequests);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RepeatedRequestReusesMeetingAndRejectsChangedPayload()
    {
        var (connectionId, _) = Connected();
        var requestId = Guid.NewGuid();
        var first = await Create(connectionId, requestId: requestId);

        var replay = await Create(connectionId, requestId: requestId);
        await Expect.Failure(() => Create(connectionId, requestId: requestId, title: "Other"), "MEETING_REQUEST_CONFLICT", 409);

        Assert.Equal(first.MeetingId, replay.MeetingId);
        Assert.Single(_w.Meetings.Meetings);
        Assert.Single(_w.Meetings.History);
        Assert.Single(_w.Benefits.ConsumeRequests);
    }

    [Trait("Type", "B")]
    [Fact]
    public async Task ScheduleAtNowIsRejected()
    {
        var (connectionId, _) = Connected();

        await Expect.Failure(() => Create(connectionId, start: TestData.T0, end: TestData.T0.AddHours(1)),
            "INVALID_MEETING_SCHEDULE", 400);

        Assert.Empty(_w.Meetings.Meetings);
        Assert.Empty(_w.Benefits.ConsumeRequests);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AmbiguousTenantContextRequiresExplicitTenant()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        _w.Meetings.Contexts.AddRange([_tenant, Guid.NewGuid()]);

        await Expect.Failure(() => Create(connection.ConnectionId, omitTenant: true), "MEMBERSHIP_BENEFIT_TENANT_REQUIRED", 400);

        Assert.Empty(_w.Meetings.Meetings);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ExhaustedMeetingAllowanceLeavesNoMeeting()
    {
        var (connectionId, _) = Connected();
        _w.Benefits.Allowed = false;

        await Expect.Failure(() => Create(connectionId), "MEMBERSHIP_BENEFIT_LIMIT_REACHED", 403);

        Assert.Empty(_w.Meetings.Meetings);
        Assert.Empty(_w.Meetings.Participants);
        Assert.Single(_w.Benefits.ConsumeRequests);
    }
}
