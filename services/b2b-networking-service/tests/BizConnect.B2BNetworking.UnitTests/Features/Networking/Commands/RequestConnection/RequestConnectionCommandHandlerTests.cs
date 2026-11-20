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

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.RequestConnection;

public sealed class RequestConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<ConnectionView> Request() =>
        new RequestConnectionCommandHandler(_w.Requests()).Handle(new RequestConnectionCommand(_w.A, _w.B, _w.Tenant, "DIRECT"), default);

    [Fact]
    public async Task RequestsConnection()
    {
        var view = await Request();

        Assert.Equal("PENDING", view.Status);
        Assert.Single(_w.Networking.History);
        Assert.Contains("BizConnect.B2BNetworking.ConnectionRequested.v1", _w.Outbox.Types);
        Assert.Equal(1, _w.Benefits.Consumed);
    }
}
