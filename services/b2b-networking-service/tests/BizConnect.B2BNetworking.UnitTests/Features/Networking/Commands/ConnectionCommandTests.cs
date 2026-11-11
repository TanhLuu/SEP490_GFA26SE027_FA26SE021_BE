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
    [Fact, UnitCase("FN-038-01", "UTCID01", "N", Pre = "A and B members of T1, not connected; A has request quota", Input = "A requests a connection to B",
        Return = "PENDING; history row; ConnectionRequested event; 1 quota used")]
    public async Task FN038_01_UTCID01_RequestsConnection()
    {
        var view = await Request();

        Assert.Equal("PENDING", view.Status);
        Assert.Single(_w.Networking.History);
        Assert.Contains("BizConnect.B2BNetworking.ConnectionRequested.v1", _w.Outbox.Types);
        Assert.Equal(1, _w.Benefits.Consumed);
    }

    [Fact, UnitCase("FN-038-02", "UTCID04", "A", Pre = "PENDING request A -> B", Input = "A accepts its own request", Return = "Still PENDING",
        Exception = "RequestFailure 403 CONNECTION_RECIPIENT_REQUIRED")]
    public async Task FN038_02_UTCID04_RequesterCannotAccept()
    {
        var c = _w.Connection();

        await Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.A, c.ConnectionId, 0), default), "CONNECTION_RECIPIENT_REQUIRED");
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
    }

    [Fact, UnitCase("FN-038-02", "UTCID02", "N", Pre = "PENDING request A -> B", Input = "B declines", Return = "DECLINED")]
    public async Task FN038_02_UTCID02_RecipientDeclines()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);

        Assert.Equal("DECLINED", (await new DeclineConnectionCommandHandler(_w.Actions()).Handle(new DeclineConnectionCommand(_w.B, c.ConnectionId, 0), default)).Status);
    }

    [Fact, UnitCase("FN-038-02", "UTCID05", "A", Pre = "Owner of A", Input = "accept an unknown connection", Return = "No data", Exception = "RequestFailure 404 CONNECTION_NOT_FOUND")]
    public Task FN038_02_UTCID05_UnknownConnection() =>
        Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.A, Guid.NewGuid(), 0), default), "CONNECTION_NOT_FOUND");

    [Fact, UnitCase("FN-038-02", "UTCID06", "A", Pre = "B's company suspended", Input = "B accepts", Return = "Still PENDING", Exception = "RequestFailure 403 ACTIVE_COMPANY_REQUIRED")]
    public async Task FN038_02_UTCID06_SuspendedCompanyCannotAnswer()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);
        _w.Needs.CompanyActive = false;

        await Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.B, c.ConnectionId, 0), default), "ACTIVE_COMPANY_REQUIRED");
    }

    // FN-038-03 End and resend requests by condition
    [Fact, UnitCase("FN-038-03", "UTCID01", "N", Pre = "A and B CONNECTED with a conversation", Input = "A ends the connection", Return = "CLOSED; conversation closed")]
    public async Task FN038_03_UTCID01_EndingClosesConversation()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);

        var view = await new CloseConnectionCommandHandler(_w.Actions()).Handle(new CloseConnectionCommand(_w.A, c.ConnectionId, 1), default);

        Assert.Equal("CLOSED", view.Status);
        Assert.Contains(c.ConnectionId, _w.Messaging.ClosedConnections);
    }

    // FN-038-04 Block or unblock a partner
    [Fact, UnitCase("FN-038-04", "UTCID01", "N", Pre = "A and B CONNECTED", Input = "A blocks B", Return = "BLOCKED by A; conversation closed")]
    public async Task FN038_04_UTCID01_BlocksPartner()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);

        var view = await new BlockConnectionCommandHandler(_w.Actions()).Handle(new BlockConnectionCommand(_w.A, c.ConnectionId, 1), default);

        Assert.Equal("BLOCKED", view.Status);
        Assert.Equal(_w.A, c.BlockedByCompanyId);
        Assert.Contains(c.ConnectionId, _w.Messaging.ClosedConnections);
    }

    // FN-041-03 Send a connection request after scanning
    [Fact, UnitCase("FN-041-03", "UTCID01", "N", Pre = "A and B members of T1, not connected", Input = "A scans B's card QR and sends a request", Return = "PENDING request A -> B")]
    public async Task FN041_03_UTCID01_ScanThenRequest()
    {
        var resolver = new Application.Features.BusinessCards.BusinessCardResolver(new CardProfiles(), new PackageAccess());

        var view = await new Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard.RequestConnectionFromBusinessCardCommandHandler(resolver, _w.Requests(), _w.Actor)
            .Handle(new(_w.A, Application.Features.BusinessCards.CompanyCardQr.For(_w.B), _w.Tenant), default);

        Assert.Equal("PENDING", view.Status);
        Assert.Single(_w.Networking.Connections);
    }

    private Task<ConnectionView> Scan(Guid scanned, bool package = true, string? qr = null) =>
        new Application.Features.BusinessCards.Commands.RequestConnectionFromBusinessCard.RequestConnectionFromBusinessCardCommandHandler(
                new Application.Features.BusinessCards.BusinessCardResolver(new CardProfiles(), new PackageAccess(package)), _w.Requests(), _w.Actor)
            .Handle(new(_w.A, qr ?? Application.Features.BusinessCards.CompanyCardQr.For(scanned), _w.Tenant), default);

    [Fact, UnitCase("FN-041-03", "UTCID04", "A", Pre = "Scanned company B has no B2B package", Input = "A scans B's card QR and sends a request",
        Return = "No connection", Exception = "RequestFailure 403 B2B_PACKAGE_REQUIRED")]
    public async Task FN041_03_UTCID04_ScannedCompanyNeedsB2BPackage()
    {
        await Expect.Failure(() => Scan(_w.B, package: false), "B2B_PACKAGE_REQUIRED");
        Assert.Empty(_w.Networking.Connections);
    }

    [Fact, UnitCase("FN-041-03", "UTCID05", "A", Pre = "A already sent B a pending request by scanning", Input = "A scans B's card again",
        Return = "Still one pending connection", Exception = "RequestFailure 409 CONNECTION_PAIR_ALREADY_PENDING")]
    public async Task FN041_03_UTCID05_SecondScanDoesNotDuplicateRequest()
    {
        await Scan(_w.B);

        await Expect.Failure(() => Scan(_w.B), "CONNECTION_PAIR_ALREADY_PENDING");
        Assert.Single(_w.Networking.Connections);
    }

    [Fact, UnitCase("FN-041-03", "UTCID06", "A", Pre = "Owner of A", Input = "QR 'bizconnect:company:v1:not-a-guid'",
        Return = "No connection", Exception = "RequestFailure 404 BUSINESS_CARD_QR_NOT_FOUND")]
    public async Task FN041_03_UTCID06_MalformedCompanyIdInQr()
    {
        await Expect.Failure(() => Scan(_w.B, qr: "bizconnect:company:v1:not-a-guid"), "BUSINESS_CARD_QR_NOT_FOUND");
        Assert.Empty(_w.Networking.Connections);
    }

    [Fact, UnitCase("FN-041-03", "UTCID07", "A", Pre = "Owner of A", Input = "A scans its own card QR",
        Return = "No connection", Exception = "RequestFailure INVALID_CONNECTION_PAIR")]
    public async Task FN041_03_UTCID07_OwnCardCannotBeConnected()
    {
        await Expect.Failure(() => Scan(_w.A), "INVALID_CONNECTION_PAIR");
        Assert.Empty(_w.Networking.Connections);
    }
}
