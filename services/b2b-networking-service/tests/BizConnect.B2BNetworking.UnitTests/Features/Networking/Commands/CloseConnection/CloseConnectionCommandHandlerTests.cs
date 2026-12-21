using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.CloseConnection;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.CloseConnection;

/// <summary>
/// Either party closes a connected relationship with the current version, closing its conversation and cancelling
/// future meetings. Pending/terminal states, stale versions, inactive companies and outsiders are rejected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CloseConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<ConnectionView> Close(Connection connection, long? version = null, Guid? company = null) =>
        new CloseConnectionCommandHandler(_w.Actions())
            .Handle(new CloseConnectionCommand(company ?? _w.Actor.CompanyId ?? _w.A, connection.ConnectionId, version ?? connection.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ConnectedPairClosesAndConversationCloses()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var conversation = ConversationRules.Open(connection, _w.A, TestData.T0);
        _w.Messaging.Conversations.Add(conversation);

        var view = await Close(connection);

        Assert.Equal(("CLOSED", 2L), (view.Status, view.Version));
        Assert.Equal((ConnectionStatus.CLOSED, TestData.T0), (connection.Status, connection.ClosedAt));
        Assert.Equal(ConversationStatus.CLOSED, conversation.Status);
        Assert.Equal(connection.ConnectionId, Assert.Single(_w.Messaging.ClosedConnections));
        var history = Assert.Single(_w.Networking.History);
        Assert.Equal((ConnectionStatus.CONNECTED, ConnectionStatus.CLOSED, _w.Actor.AccountId),
            (history.FromStatus, history.ToStatus, history.ChangedByAccountId));
        Assert.Contains("BizConnect.B2BNetworking.ConnectionClosed.v1", _w.Outbox.Types);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ClosingCancelsFutureMeetings()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var meeting = MeetingRules.Create(connection.ConnectionId, _w.Actor.AccountId!.Value, "Future", null, "ONLINE", null,
            "https://meet.com/x", TestData.T0.AddDays(2), TestData.T0.AddDays(2).AddHours(1), TestData.T0);
        _w.Meetings.Meetings.Add(meeting);

        await Close(connection);

        Assert.Equal(MeetingStatus.CANCELLED, meeting.Status);
        Assert.Equal("CANCELLED", Assert.Single(_w.Meetings.History).EventType);
        Assert.Contains("BizConnect.B2BNetworking.MeetingCancelled.v1", _w.Outbox.Types);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionIsRejected()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);

        await Expect.Failure(() => Close(connection, version: 0), "CONNECTION_VERSION_CONFLICT", 409);

        Assert.Equal(ConnectionStatus.CONNECTED, connection.Status);
        Assert.Empty(_w.Networking.History);
    }
}
