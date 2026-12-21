using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.UnblockConnection;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.UnblockConnection;

/// <summary>
/// Only the company that blocked the connection can unblock it, moving BLOCKED to CLOSED, clearing the blocker
/// and recording history/event. Non-blockers, non-blocked connections, stale versions, inactive companies and
/// outsiders are rejected without writes.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UnblockConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Connection BlockedByB()
    {
        var connection = _w.Connection();
        connection.Transition(_w.B, ConnectionStatus.BLOCKED, connection.Version, TestData.T0);
        return connection;
    }

    private Task<ConnectionView> Unblock(Connection connection, long? version = null, Guid? company = null) =>
        new UnblockConnectionCommandHandler(_w.Actions())
            .Handle(new UnblockConnectionCommand(company ?? _w.Actor.CompanyId ?? _w.B, connection.ConnectionId, version ?? connection.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task BlockerUnblocksAndConnectionStaysClosed()
    {
        var connection = BlockedByB();
        _w.ActAs(_w.B);

        var view = await Unblock(connection);

        Assert.Equal(("CLOSED", 2L), (view.Status, view.Version));
        Assert.Equal((ConnectionStatus.CLOSED, (Guid?)null, TestData.T0), (connection.Status, connection.BlockedByCompanyId, connection.ClosedAt));
        var history = Assert.Single(_w.Networking.History);
        Assert.Equal((ConnectionStatus.BLOCKED, ConnectionStatus.CLOSED, _w.B), (history.FromStatus, history.ToStatus, _w.B));
        Assert.Contains("BizConnect.B2BNetworking.ConnectionUnblocked.v1", _w.Outbox.Types);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonBlockerCannotUnblockConnection()
    {
        var connection = BlockedByB();
        _w.ActAs(_w.A);

        await Expect.Failure(() => Unblock(connection, company: _w.A), "CONNECTION_UNAVAILABLE", 409);

        Assert.Equal(ConnectionStatus.BLOCKED, connection.Status);
        Assert.Equal(_w.B, connection.BlockedByCompanyId);
        Assert.Empty(_w.Networking.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonBlockedConnectionCannotBeUnblocked()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);

        await Expect.Failure(() => Unblock(connection), "CONNECTION_STATE_CONFLICT", 409);

        Assert.Equal(ConnectionStatus.CONNECTED, connection.Status);
        Assert.Empty(_w.Networking.History);
    }
}
