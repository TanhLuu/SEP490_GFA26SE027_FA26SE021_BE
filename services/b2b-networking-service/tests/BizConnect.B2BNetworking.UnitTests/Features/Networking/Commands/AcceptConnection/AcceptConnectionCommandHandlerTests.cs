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

    [Fact]
    public async Task RequesterCannotAccept()
    {
        var c = _w.Connection();

        await Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.A, c.ConnectionId, 0), default), "CONNECTION_RECIPIENT_REQUIRED");
        Assert.Equal(ConnectionStatus.PENDING, c.Status);
    }

    [Fact]
    public Task UnknownConnection() =>
        Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.A, Guid.NewGuid(), 0), default), "CONNECTION_NOT_FOUND");

    [Fact]
    public async Task SuspendedCompanyCannotAnswer()
    {
        var c = _w.Connection();
        _w.ActAs(_w.B);
        _w.Needs.CompanyActive = false;

        await Expect.Failure(() => new AcceptConnectionCommandHandler(_w.Actions()).Handle(new AcceptConnectionCommand(_w.B, c.ConnectionId, 0), default), "ACTIVE_COMPANY_REQUIRED");
    }
}
