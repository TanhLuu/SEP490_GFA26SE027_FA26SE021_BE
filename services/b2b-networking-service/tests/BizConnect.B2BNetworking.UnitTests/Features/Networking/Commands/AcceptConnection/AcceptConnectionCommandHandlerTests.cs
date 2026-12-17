using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.BlockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.CloseConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.UnblockConnection;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.WithdrawConnection;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.AcceptConnection;

public sealed class AcceptConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<ConnectionView> Accept(Guid id, IEventConnectionVerifier? verifier = null) =>
        new AcceptConnectionCommandHandler(_w.Actions(verifier)).Handle(new(_w.B, id, 0), default);

    [Fact]
    public async Task CannotAcceptAfterLeavingButCanStillDecline()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);
        _w.Networking.Add(ConnectionContextRules.Create(c.ConnectionId, _w.Tenant, "DIRECT", null, c.RequestedAt));
        _w.Needs.ScopesEligible = false;
        await Expect.Failure(() => Accept(c.ConnectionId), "SAME_TENANT_MEMBERSHIP_REQUIRED");
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
        await _w.Actions().TransitionAsync(_w.B, c.ConnectionId, "DECLINED", 0, default);
        Assert.Equal(ConnectionStatus.DECLINED, c.Status);
    }

    [Fact]
    public async Task OldSourceCannotAuthorizeANewInvitation()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);
        _w.Networking.Add(ConnectionContextRules.Create(c.ConnectionId, _w.Tenant, "DIRECT", null, c.RequestedAt.AddDays(-1)));
        await Expect.Failure(() => Accept(c.ConnectionId), "CONNECTION_SOURCE_UNAVAILABLE");
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
    }

    private sealed class Verifier(bool matches) : IEventConnectionVerifier
    {
        public Task<EventContextProof> VerifyAsync(Guid id, Guid tenant, Guid from, Guid to, CancellationToken ct) =>
            Task.FromResult(new EventContextProof(matches ? id : Guid.NewGuid(), tenant, CompanyPairRules.Create(from, to), true));
    }

    [Fact]
    public async Task OnlyMatchingEventProofAllowsCrossAssociation()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);
        _w.Needs.ScopesEligible = false;
        _w.Networking.Add(ConnectionContextRules.Create(c.ConnectionId, _w.Tenant, "EVENT", Guid.NewGuid(), c.RequestedAt));
        await Expect.Failure(() => Accept(c.ConnectionId, new Verifier(false)), "EVENT_CONTEXT_PROOF_REQUIRED");
        Assert.Equal("CONNECTED", (await Accept(c.ConnectionId, new Verifier(true))).Status);
    }

    [Fact]
    public async Task SuspendedRequesterCannotBeAccepted()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);
        _w.Needs.InactiveCompanyId = _w.A;
        await Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(
            new AcceptConnectionCommand(_w.B, c.ConnectionId, 0), default), "ACTIVE_COMPANIES_REQUIRED");
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
        Assert.Empty(_w.Networking.History);
    }

    [Fact]
    public async Task RequesterCannotAccept()
    {
        var c = _w.Connection();

        await Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.A, c.ConnectionId, 0), default), "CONNECTION_RECIPIENT_REQUIRED");
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
    }
}
