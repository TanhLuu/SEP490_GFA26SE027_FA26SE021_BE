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

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.BlockConnection;

public sealed class BlockConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    [Fact]
    public async Task BlocksPartner()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);

        var view = await new BlockConnectionCommandHandler(_w.Actions()).Handle(new BlockConnectionCommand(_w.A, c.ConnectionId, 1), default);

        Assert.Equal("BLOCKED", view.Status);
        Assert.Equal(_w.A, c.BlockedByCompanyId);
        Assert.Contains(c.ConnectionId, _w.Messaging.ClosedConnections);
    }
}
