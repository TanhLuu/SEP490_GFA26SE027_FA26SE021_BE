using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.WithdrawConnection;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.WithdrawConnection;

public sealed class WithdrawConnectionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    [Fact]
    public async Task RequesterWithdrawsPendingRequest()
    {
        var c = _w.Connection();

        var view = await new WithdrawConnectionCommandHandler(_w.Actions()).Handle(new(_w.A, c.ConnectionId, c.Version), default);

        Assert.Equal("CANCELLED", view.Status);
    }

    [Fact]
    public Task ConnectedPairCannotBeWithdrawn()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);
        return Assert.ThrowsAsync<RequestFailure>(() => new WithdrawConnectionCommandHandler(_w.Actions()).Handle(new(_w.A, c.ConnectionId, c.Version), default));
    }

    [Fact]
    public Task UnknownConnectionIsNotFound() =>
        Expect.Failure(() => new WithdrawConnectionCommandHandler(_w.Actions()).Handle(new(_w.A, Guid.NewGuid(), 1), default), "CONNECTION_NOT_FOUND");
}
