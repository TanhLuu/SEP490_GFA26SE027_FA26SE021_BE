using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineConnection;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.DeclineConnection;

/// <summary>
/// Only the recipient company can decline a pending request with the current version. Declining records the
/// terminal DECLINED state, closed time, history and event; requesters, connected pairs, stale versions, blockers
/// and unrelated companies are rejected without writes.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DeclineConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<ConnectionView> Decline(Connection connection, long? version = null, Guid? company = null) =>
        new DeclineConnectionCommandHandler(_w.Actions())
            .Handle(new DeclineConnectionCommand(company ?? _w.Actor.CompanyId ?? _w.B, connection.ConnectionId, version ?? connection.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RecipientDeclinesPendingRequest()
    {
        var connection = _w.Connection();
        _w.ActAs(_w.B);

        var view = await Decline(connection);

        Assert.Equal(("DECLINED", 1L), (view.Status, view.Version));
        Assert.Equal((ConnectionStatus.DECLINED, TestData.T0), (connection.Status, connection.ClosedAt));
        var history = Assert.Single(_w.Networking.History);
        Assert.Equal((ConnectionStatus.PENDING, ConnectionStatus.DECLINED, _w.Actor.AccountId),
            (history.FromStatus, history.ToStatus, history.ChangedByAccountId));
        Assert.Contains("BizConnect.B2BNetworking.ConnectionDeclined.v1", _w.Outbox.Types);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RequesterCannotDeclineOwnRequest()
    {
        var connection = _w.Connection();

        await Expect.Failure(() => Decline(connection, company: _w.A), "CONNECTION_RECIPIENT_REQUIRED", 403);

        Assert.Equal(ConnectionStatus.PENDING, connection.Status);
        Assert.Empty(_w.Networking.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ConnectedPairCannotBeDeclined()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        _w.ActAs(_w.B);

        await Expect.Failure(() => Decline(connection), "CONNECTION_STATE_CONFLICT", 409);

        Assert.Equal(ConnectionStatus.CONNECTED, connection.Status);
        Assert.Empty(_w.Networking.History);
    }
}
