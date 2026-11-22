using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnection;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Queries.GetConnection;

public sealed class GetConnectionQueryHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<ConnectionDetailView> Get(Guid connection, int page = 1) =>
        new GetConnectionQueryHandler(_w.Actor, _w.Networking).Handle(new(_w.A, connection, page), default);

    [Fact]
    public async Task PartyReadsConnection()
    {
        var c = _w.Connection();

        Assert.Equal(c.ConnectionId, (await Get(c.ConnectionId)).Connection.ConnectionId);
    }

    [Fact]
    public Task UnknownConnectionIsNotFound() => Expect.Failure(() => Get(Guid.NewGuid()), "CONNECTION_NOT_FOUND");

    [Fact]
    public Task InvalidContextPageIsRejected() => Expect.Failure(() => Get(_w.Connection().ConnectionId, 0), "INVALID_PAGINATION");
}
