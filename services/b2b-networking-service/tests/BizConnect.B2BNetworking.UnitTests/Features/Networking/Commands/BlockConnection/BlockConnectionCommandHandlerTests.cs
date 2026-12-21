using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.BlockConnection;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.BlockConnection;

/// <summary>
/// A participant can block a pending or connected relationship with the current version. Blocking records the
/// blocker, closes the conversation and cancels only future meetings; terminal states, stale versions, inactive
/// companies, outsiders and the blocked party are rejected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class BlockConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<ConnectionView> Block(Connection connection, long? version = null, Guid? company = null) =>
        new BlockConnectionCommandHandler(_w.Actions())
            .Handle(new BlockConnectionCommand(company ?? _w.Actor.CompanyId ?? _w.A, connection.ConnectionId, version ?? connection.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ConnectedPairCanBeBlockedAndConversationCloses()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var conversation = ConversationRules.Open(connection, _w.A, TestData.T0);
        _w.Messaging.Conversations.Add(conversation);

        var view = await Block(connection);

        Assert.Equal(("BLOCKED", 2L), (view.Status, view.Version));
        Assert.Equal((ConnectionStatus.BLOCKED, _w.A, TestData.T0), (connection.Status, connection.BlockedByCompanyId, connection.ClosedAt));
        Assert.Equal(ConversationStatus.CLOSED, conversation.Status);
        var history = Assert.Single(_w.Networking.History);
        Assert.Equal((ConnectionStatus.CONNECTED, ConnectionStatus.BLOCKED, _w.Actor.AccountId),
            (history.FromStatus, history.ToStatus, history.ChangedByAccountId));
        Assert.Contains("BizConnect.B2BNetworking.ConnectionBlocked.v1", _w.Outbox.Types);
        Assert.Equal(connection.ConnectionId, Assert.Single(_w.Messaging.ClosedConnections));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OnlyFutureMeetingsAreCancelled()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var owner = _w.Actor.AccountId!.Value;
        var started = MeetingRules.Create(connection.ConnectionId, owner, "Started", null, "ONLINE", null,
            "https://meet.com/a", TestData.T0.AddDays(1), TestData.T0.AddDays(1).AddHours(1), TestData.T0);
        started.Status = MeetingStatus.CONFIRMED;
        started.StartsAt = TestData.T0;
        var futureProposed = MeetingRules.Create(connection.ConnectionId, owner, "Proposed", null, "ONLINE", null,
            "https://meet.com/b", TestData.T0.AddDays(2), TestData.T0.AddDays(2).AddHours(1), TestData.T0);
        var futureConfirmed = MeetingRules.Create(connection.ConnectionId, owner, "Confirmed", null, "ONLINE", null,
            "https://meet.com/c", TestData.T0.AddDays(3), TestData.T0.AddDays(3).AddHours(1), TestData.T0);
        futureConfirmed.Status = MeetingStatus.CONFIRMED;
        _w.Meetings.Meetings.AddRange([started, futureProposed, futureConfirmed]);

        await Block(connection);

        Assert.Equal(MeetingStatus.CONFIRMED, started.Status);
        Assert.Equal(MeetingStatus.CANCELLED, futureProposed.Status);
        Assert.Equal(MeetingStatus.CANCELLED, futureConfirmed.Status);
        Assert.Equal(2, _w.Meetings.History.Count);
        Assert.Equal(2, _w.Outbox.Types.Count(t => t.EndsWith("MeetingCancelled.v1")));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task BlockedByOtherCompanyCannotBlockAgain()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        connection.Transition(_w.B, ConnectionStatus.BLOCKED, connection.Version, TestData.T0);

        await Expect.Failure(() => Block(connection), "CONNECTION_UNAVAILABLE", 409);

        Assert.Equal(_w.B, connection.BlockedByCompanyId);
        Assert.Empty(_w.Networking.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task TerminalConnectionCannotBeBlocked()
    {
        var connection = _w.Connection(ConnectionStatus.CLOSED);

        await Expect.Failure(() => Block(connection), "CONNECTION_STATE_CONFLICT", 409);

        Assert.Equal(ConnectionStatus.CLOSED, connection.Status);
        Assert.Empty(_w.Networking.History);
    }
}
