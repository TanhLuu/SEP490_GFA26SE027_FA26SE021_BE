using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptConnection;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.AcceptConnection;

/// <summary>
/// Only the recipient company can accept a pending request with the current version, an active company and a
/// valid invitation source (same-tenant membership or a matching event proof). Acceptance connects the pair,
/// records history/event and reopens an existing conversation; stale, blocked, source-less or already-connected
/// requests are rejected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class AcceptConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private sealed class Verifier(bool matches, bool allowsCrossAssociation = true) : IEventConnectionVerifier
    {
        public Task<EventContextProof> VerifyAsync(Guid id, Guid tenant, Guid from, Guid to, CancellationToken ct) =>
            Task.FromResult(new EventContextProof(matches ? id : Guid.NewGuid(), tenant, CompanyPairRules.Create(from, to), allowsCrossAssociation));
    }

    private Connection PendingWithDirectSource()
    {
        var connection = _w.Connection();
        _w.Networking.Add(ConnectionContextRules.Create(connection.ConnectionId, _w.Tenant, "DIRECT", null, connection.RequestedAt));
        return connection;
    }

    private Task<ConnectionView> Accept(Connection connection, long? version = null, Guid? company = null,
        IEventConnectionVerifier? verifier = null) =>
        new AcceptConnectionCommandHandler(_w.Actions(verifier))
            .Handle(new AcceptConnectionCommand(company ?? _w.Actor.CompanyId ?? _w.B, connection.ConnectionId, version ?? connection.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RecipientAcceptsPendingRequest()
    {
        var connection = PendingWithDirectSource();
        _w.ActAs(_w.B);

        var view = await Accept(connection);

        Assert.Equal(("CONNECTED", 1L), (view.Status, view.Version));
        Assert.Equal((ConnectionStatus.CONNECTED, TestData.T0, (DateTimeOffset?)null), (connection.Status, connection.ConnectedAt, connection.ClosedAt));
        var history = Assert.Single(_w.Networking.History);
        Assert.Equal((ConnectionStatus.PENDING, ConnectionStatus.CONNECTED, _w.Actor.AccountId), (history.FromStatus, history.ToStatus, history.ChangedByAccountId));
        Assert.Contains("BizConnect.B2BNetworking.ConnectionConnected.v1", _w.Outbox.Types);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RequesterCannotAcceptOwnRequest()
    {
        var connection = PendingWithDirectSource();
        _w.ActAs(_w.A);

        await Expect.Failure(() => Accept(connection), "CONNECTION_RECIPIENT_REQUIRED", 403);

        Assert.Equal(ConnectionStatus.PENDING, connection.Status);
        Assert.Empty(_w.Networking.History);
        Assert.Empty(_w.Outbox.Messages);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task OldSourceCannotAuthorizeANewInvitation()
    {
        var connection = _w.Connection();
        _w.Networking.Add(ConnectionContextRules.Create(connection.ConnectionId, _w.Tenant, "DIRECT", null, connection.RequestedAt.AddDays(-1)));
        _w.ActAs(_w.B);

        await Expect.Failure(() => Accept(connection), "CONNECTION_SOURCE_UNAVAILABLE", 409);

        Assert.Equal(ConnectionStatus.PENDING, connection.Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RevokedMembershipBlocksAcceptance()
    {
        var connection = PendingWithDirectSource();
        _w.ActAs(_w.B);
        _w.Needs.ScopesEligible = false;

        await Expect.Failure(() => Accept(connection), "SAME_TENANT_MEMBERSHIP_REQUIRED", 403);

        Assert.Equal(ConnectionStatus.PENDING, connection.Status);
        Assert.Empty(_w.Networking.History);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EventProofMustMatchInvitationEventContext()
    {
        var eventId = Guid.NewGuid();
        var connection = _w.Connection();
        _w.Networking.Add(ConnectionContextRules.Create(connection.ConnectionId, _w.Tenant, "EVENT", eventId, connection.RequestedAt));
        _w.ActAs(_w.B);
        _w.Needs.ScopesEligible = false;

        await Expect.Failure(() => Accept(connection, verifier: new Verifier(false)), "EVENT_CONTEXT_PROOF_REQUIRED", 403);
        Assert.Equal(ConnectionStatus.PENDING, connection.Status);

        var view = await Accept(connection, verifier: new Verifier(true));

        Assert.Equal("CONNECTED", view.Status);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task BlockedByOtherCompanyCannotBeAccepted()
    {
        var connection = PendingWithDirectSource();
        connection.Transition(_w.B, ConnectionStatus.BLOCKED, connection.Version, TestData.T0);
        _w.ActAs(_w.A);

        await Expect.Failure(() => Accept(connection), "CONNECTION_UNAVAILABLE", 409);

        Assert.Equal(ConnectionStatus.BLOCKED, connection.Status);
        Assert.Empty(_w.Networking.History);
    }
}
