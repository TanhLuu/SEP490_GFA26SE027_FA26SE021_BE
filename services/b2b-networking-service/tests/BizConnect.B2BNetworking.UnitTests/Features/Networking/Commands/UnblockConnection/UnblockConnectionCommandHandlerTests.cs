using BizConnect.B2BNetworking.Application.Features.Networking.Commands.UnblockConnection;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.UnblockConnection;

public sealed class UnblockConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    [Fact]
    public async Task BlockerUnblocksAndConnectionStaysClosed()
    {
        var c = _w.Connection(ConnectionStatus.BLOCKED);
        _w.ActAs(_w.B);

        var view = await new UnblockConnectionCommandHandler(_w.Actions()).Handle(new(_w.B, c.ConnectionId, c.Version), default);

        Assert.Equal("CLOSED", view.Status);
    }

    [Fact]
    public Task OnlyBlockedConnectionCanBeUnblocked()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);
        _w.ActAs(_w.B);
        return Assert.ThrowsAsync<Application.Common.RequestFailure>(() => new UnblockConnectionCommandHandler(_w.Actions()).Handle(new(_w.B, c.ConnectionId, c.Version), default));
    }
}
