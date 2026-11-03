using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.BlockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.CloseConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.UnblockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.WithdrawConnection;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands;

public sealed class ConnectionCommandTests
{
    private readonly NetworkWorld _w = new();

    private Task<ConnectionView> Request() =>
        new RequestConnectionCommandHandler(_w.Requests()).Handle(new RequestConnectionCommand(_w.A, _w.B, _w.Tenant, "DIRECT"), default);

    // FN-038-01 Send or withdraw a connection request
    [Fact, UnitCase("FN-038-01", "UTCID07", "N", Pre = "A and B members of T1, not connected; A has request quota", Input = "A requests a connection to B",
        Return = "PENDING; history row; ConnectionRequested event; 1 quota used")]
    public async Task FN038_01_UTCID07_RequestsConnection()
    {
        var view = await Request();

        Assert.Equal("PENDING", view.Status);
        Assert.Single(_w.Networking.History);
        Assert.Contains("BizConnect.B2BNetworking.ConnectionRequested.v1", _w.Outbox.Types);
        Assert.Equal(1, _w.Benefits.Consumed);
    }

    [Fact, UnitCase("FN-038-01", "UTCID08", "A", Pre = "Request A -> B already PENDING", Input = "A requests again", Return = "No second request",
        Exception = "RequestFailure 409 CONNECTION_PAIR_ALREADY_PENDING")]
    public async Task FN038_01_UTCID08_PendingPairIsNotDuplicated()
    {
        _w.Connection();

        await Expect.Failure(Request, "CONNECTION_PAIR_ALREADY_PENDING");
        Assert.Single(_w.Networking.Connections);
    }

    [Fact, UnitCase("FN-038-01", "UTCID09", "A", Pre = "A's package request quota is used up", Input = "A requests a connection", Return = "No request",
        Exception = "RequestFailure 403 MEMBERSHIP_BENEFIT_LIMIT_REACHED")]
    public async Task FN038_01_UTCID09_QuotaLimitsRequests()
    {
        _w.Benefits.Allowed = false;

        await Expect.Failure(Request, "MEMBERSHIP_BENEFIT_LIMIT_REACHED");
        Assert.Empty(_w.Networking.Connections);
    }

    [Fact, UnitCase("FN-038-01", "UTCID10", "A", Pre = "B is not an eligible member of T1", Input = "A requests a connection in T1", Return = "No request",
        Exception = "RequestFailure 403 SAME_TENANT_MEMBERSHIP_REQUIRED")]
    public Task FN038_01_UTCID10_BothMustBeMembers()
    {
        _w.Needs.ScopesEligible = false;
        return Expect.Failure(Request, "SAME_TENANT_MEMBERSHIP_REQUIRED");
    }

    [Fact, UnitCase("FN-038-01", "UTCID11", "N", Pre = "PENDING request from A", Input = "A withdraws it", Return = "CANCELLED")]
    public async Task FN038_01_UTCID11_WithdrawsRequest()
    {
        var c = _w.Connection();

        var view = await new WithdrawConnectionCommandHandler(_w.Actions()).Handle(new WithdrawConnectionCommand(_w.A, c.ConnectionId, 0), default);

        Assert.Equal("CANCELLED", view.Status);
    }

    // FN-038-02 View, accept or decline requests
    [Fact, UnitCase("FN-038-02", "UTCID05", "N", Pre = "PENDING request A -> B", Input = "B accepts", Return = "CONNECTED; ConnectionConnected event")]
    public async Task FN038_02_UTCID05_RecipientAccepts()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);

        var view = await new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.B, c.ConnectionId, 0), default);

        Assert.Equal("CONNECTED", view.Status);
        Assert.Contains("BizConnect.B2BNetworking.ConnectionConnected.v1", _w.Outbox.Types);
    }

    [Fact, UnitCase("FN-038-02", "UTCID06", "A", Pre = "PENDING request A -> B", Input = "A accepts its own request", Return = "Still PENDING",
        Exception = "RequestFailure 403 CONNECTION_RECIPIENT_REQUIRED")]
    public async Task FN038_02_UTCID06_RequesterCannotAccept()
    {
        var c = _w.Connection();

        await Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.A, c.ConnectionId, 0), default), "CONNECTION_RECIPIENT_REQUIRED");
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
    }

    [Fact, UnitCase("FN-038-02", "UTCID07", "N", Pre = "PENDING request A -> B", Input = "B declines", Return = "DECLINED")]
    public async Task FN038_02_UTCID07_RecipientDeclines()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);

        Assert.Equal("DECLINED", (await new DeclineConnectionCommandHandler(_w.Actions()).Handle(new DeclineConnectionCommand(_w.B, c.ConnectionId, 0), default)).Status);
    }

    [Fact, UnitCase("FN-038-02", "UTCID08", "A", Pre = "Owner of A", Input = "accept an unknown connection", Return = "No data", Exception = "RequestFailure 404 CONNECTION_NOT_FOUND")]
    public Task FN038_02_UTCID08_UnknownConnection() =>
        Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.A, Guid.NewGuid(), 0), default), "CONNECTION_NOT_FOUND");

    [Fact, UnitCase("FN-038-02", "UTCID09", "A", Pre = "B's company suspended", Input = "B accepts", Return = "Still PENDING", Exception = "RequestFailure 403 ACTIVE_COMPANY_REQUIRED")]
    public async Task FN038_02_UTCID09_SuspendedCompanyCannotAnswer()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);
        _w.Needs.CompanyActive = false;

        await Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.B, c.ConnectionId, 0), default), "ACTIVE_COMPANY_REQUIRED");
    }

    // FN-038-03 End and resend requests by condition
    [Fact, UnitCase("FN-038-03", "UTCID04", "N", Pre = "A and B CONNECTED with a conversation", Input = "A ends the connection", Return = "CLOSED; conversation closed")]
    public async Task FN038_03_UTCID04_EndingClosesConversation()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);

        var view = await new CloseConnectionCommandHandler(_w.Actions()).Handle(new CloseConnectionCommand(_w.A, c.ConnectionId, 1), default);

        Assert.Equal("CLOSED", view.Status);
        Assert.Contains(c.ConnectionId, _w.Messaging.ClosedConnections);
    }

    // FN-038-04 Block or unblock a partner
    [Fact, UnitCase("FN-038-04", "UTCID04", "N", Pre = "A and B CONNECTED", Input = "A blocks B", Return = "BLOCKED by A; conversation closed")]
    public async Task FN038_04_UTCID04_BlocksPartner()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);

        var view = await new BlockConnectionCommandHandler(_w.Actions()).Handle(new BlockConnectionCommand(_w.A, c.ConnectionId, 1), default);

        Assert.Equal("BLOCKED", view.Status);
        Assert.Equal(_w.A, c.BlockedByCompanyId);
        Assert.Contains(c.ConnectionId, _w.Messaging.ClosedConnections);
    }

    [Fact, UnitCase("FN-038-04", "UTCID05", "N", Pre = "A blocked B", Input = "A unblocks", Return = "CLOSED; ConnectionUnblocked event")]
    public async Task FN038_04_UTCID05_UnblocksPartner()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);
        c.Transition(_w.A, ConnectionStatus.BLOCKED, 1, TestData.T0);

        var view = await new UnblockConnectionCommandHandler(_w.Actions()).Handle(new UnblockConnectionCommand(_w.A, c.ConnectionId, 2), default);

        Assert.Equal("CLOSED", view.Status);
        Assert.Contains("BizConnect.B2BNetworking.ConnectionUnblocked.v1", _w.Outbox.Types);
    }

    // FN-041-03 Send a connection request after scanning
    [Fact, UnitCase("FN-041-03", "UTCID04", "N", Pre = "A and B members of T1, not connected", Input = "A scans B's card QR and sends a request", Return = "PENDING request A -> B")]
    public async Task FN041_03_UTCID04_ScanThenRequest()
    {
        var resolver = new Application.Features.BusinessCards.BusinessCardResolver(new CardProfiles(), new PackageAccess());

        var view = await new Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard.RequestConnectionFromBusinessCardCommandHandler(resolver, _w.Requests(), _w.Actor)
            .Handle(new(_w.A, Application.Features.BusinessCards.CompanyCardQr.For(_w.B), _w.Tenant), default);

        Assert.Equal("PENDING", view.Status);
        Assert.Single(_w.Networking.Connections);
    }
}
