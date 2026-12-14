using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CreateMeeting;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Meetings.Commands.CreateMeeting;
/// <summary>A meeting is proposed from a conversation, so the counterpart's representative is invited by the server.</summary>
public sealed class CreateMeetingCommandHandlerTests
{
    private readonly NetworkWorld _w = new();
    private readonly Guid _tenant = Guid.NewGuid();

    private Task<MeetingView> Create(Guid connectionId, params CompanyRepresentative[] counterpart) =>
        new CreateMeetingCommandHandler(_w.Meetings, _w.Work, _w.Actor, _w.Clock, _w.Benefits.Gate, _w.MeetingActions(), new Representatives(counterpart))
            .Handle(new CreateMeetingCommand(_w.A, connectionId, "Họp giao thương", null, "ONLINE", null, "https://meet.com/xyz",
                TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), _tenant), default);

    private sealed class Representatives(CompanyRepresentative[] people) : ICompanyRepresentativeDirectory
    {
        public Task<IReadOnlyList<CompanyRepresentative>> GetAsync(Guid company, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<CompanyRepresentative>>(people.Where(p => p.CompanyId == company).ToList());
    }

    [Fact]
    public async Task TheCounterpartRepresentativeIsInvitedWithoutBeingChosen()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        _w.Meetings.Contexts.Add(_tenant);
        var representative = Guid.NewGuid();

        var meeting = await Create(connection.ConnectionId, new CompanyRepresentative(_w.B, representative, "Đại diện B"));

        var participants = _w.Meetings.Participants.Where(p => p.MeetingId == meeting.MeetingId).ToList();
        Assert.Equal(2, participants.Count);
        Assert.Contains(participants, p => p.CompanyId == _w.A && p.AccountId == _w.Actor.AccountId);
        Assert.Contains(participants, p => p.CompanyId == _w.B && p.AccountId == representative);
    }

    [Fact]
    public async Task ACounterpartWithoutARepresentativeCannotBeInvited()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        _w.Meetings.Contexts.Add(_tenant);

        var failure = await Assert.ThrowsAsync<RequestFailure>(() => Create(connection.ConnectionId));

        Assert.Equal("MEETING_COUNTERPART_REPRESENTATIVE_REQUIRED", failure.Code);
        Assert.Empty(_w.Meetings.Meetings);
    }

    [Fact]
    public async Task RepeatedRequestReusesMeetingAndRejectsChangedPayload()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        _w.Meetings.Contexts.Add(_tenant);
        var handler = new CreateMeetingCommandHandler(_w.Meetings, _w.Work, _w.Actor, _w.Clock, _w.Benefits.Gate,
            _w.MeetingActions(), new Representatives([new(_w.B, Guid.NewGuid(), "Partner")]));
        var request = new CreateMeetingCommand(_w.A, connection.ConnectionId, "Meeting", null, "ONLINE", null,
            "https://meet.com/xyz", TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), _tenant, Guid.NewGuid());

        var created = await handler.Handle(request, default);
        Assert.Equal(created.MeetingId, (await handler.Handle(request, default)).MeetingId);
        var failure = await Assert.ThrowsAsync<RequestFailure>(() => handler.Handle(request with { Title = "Other" }, default));
        Assert.Equal("MEETING_REQUEST_CONFLICT", failure.Code);
        Assert.Single(_w.Meetings.Meetings);
        Assert.Single(_w.Meetings.History);
    }
}
