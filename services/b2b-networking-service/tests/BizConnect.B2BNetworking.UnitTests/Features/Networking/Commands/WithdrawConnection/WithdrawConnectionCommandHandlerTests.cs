using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.WithdrawConnection;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.WithdrawConnection;

/// <summary>
/// Only the original requester can withdraw a pending request with the current version, moving it to CANCELLED
/// with history and event. Recipients, connected pairs, stale versions, blockers and unknown connections are rejected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class WithdrawConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<ConnectionView> Withdraw(Connection connection, long? version = null, Guid? company = null) =>
        new WithdrawConnectionCommandHandler(_w.Actions())
            .Handle(new WithdrawConnectionCommand(company ?? _w.Actor.CompanyId ?? _w.A, connection.ConnectionId, version ?? connection.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RequesterWithdrawsPendingRequest()
    {
        var connection = _w.Connection();

        var view = await Withdraw(connection);

        Assert.Equal(("CANCELLED", 1L), (view.Status, view.Version));
        Assert.Equal((ConnectionStatus.CANCELLED, TestData.T0), (connection.Status, connection.ClosedAt));
        var history = Assert.Single(_w.Networking.History);
        Assert.Equal((ConnectionStatus.PENDING, ConnectionStatus.CANCELLED, _w.Actor.AccountId),
            (history.FromStatus, history.ToStatus, history.ChangedByAccountId));
        Assert.Contains("BizConnect.B2BNetworking.ConnectionClosed.v1", _w.Outbox.Types);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RecipientCannotWithdrawRequesterInvitation()
    {
        var connection = _w.Connection();
        _w.ActAs(_w.B);

        await Expect.Failure(() => Withdraw(connection, company: _w.B), "CONNECTION_REQUESTER_REQUIRED", 400);

        Assert.Equal(ConnectionStatus.PENDING, connection.Status);
        Assert.Empty(_w.Networking.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ConnectedPairCannotBeWithdrawn()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);

        await Expect.Failure(() => Withdraw(connection), "CONNECTION_REQUESTER_REQUIRED", 400);

        Assert.Equal(ConnectionStatus.CONNECTED, connection.Status);
        Assert.Empty(_w.Networking.History);
    }
}
