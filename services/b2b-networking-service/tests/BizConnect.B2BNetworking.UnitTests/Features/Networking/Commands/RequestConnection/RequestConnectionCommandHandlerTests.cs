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

    [Theory]
    [InlineData(ConnectionStatus.DECLINED)]
    [InlineData(ConnectionStatus.CANCELLED)]
    public async Task OnlyOriginalSenderWaits(ConnectionStatus status)
    {
        var c = _w.Connection();
        c.Transition(status == ConnectionStatus.DECLINED ? _w.B : _w.A, status, 0, TestData.T0);
        await Expect.Failure(() => Request(), "CONNECTION_RETRY_COOLDOWN");
        _w.ActAs(_w.B);
        var result = await _w.Requests().RequestAsync(new(_w.B, _w.A, _w.Tenant, "DIRECT"), default);
        Assert.Equal(c.ConnectionId, result.ConnectionId);
        Assert.Equal(_w.B, result.RequestedByCompanyId);
        Assert.Equal("PENDING", result.Status);
    }

    [Fact]
    public async Task BothCompaniesWaitAfterClosing()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);
        c.Transition(_w.A, ConnectionStatus.CLOSED, c.Version, TestData.T0);
        await Expect.Failure(() => Request(), "CONNECTION_RETRY_COOLDOWN");
        _w.ActAs(_w.B);
        await Expect.Failure(() => _w.Requests().RequestAsync(new(_w.B, _w.A, _w.Tenant, "DIRECT"), default), "CONNECTION_RETRY_COOLDOWN");
    }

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
