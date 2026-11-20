using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetConnections;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Queries.GetConnections;

public sealed class GetConnectionsQueryHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<PagedResult<ConnectionView>> List(GetConnectionsQuery query) => new GetConnectionsQueryHandler(_w.Actor, _w.Networking).Handle(query, default);

    [Fact]
    public async Task ListsConnectionsOfCompany()
    {
        _w.Connection(ConnectionStatus.CONNECTED);

        var page = await List(new(_w.A, "CONNECTED", Direction: "OUTGOING", Keyword: "ABC"));

        Assert.Single(page.Items);
        Assert.Equal(("CONNECTED", "OUTGOING", "ABC"), (_w.Networking.LastConnectionFilter!.Value.Status, _w.Networking.LastConnectionFilter.Value.Direction, _w.Networking.LastConnectionFilter.Value.Keyword));
    }

    [Fact]
    public Task UnknownDirectionIsRejected() => Expect.Failure(() => List(new(_w.A, Direction: "BOTH")), "INVALID_CONNECTION_DIRECTION");

    [Fact]
    public Task UnknownStatusIsRejected() => Expect.Failure(() => List(new(_w.A, "FRIENDS")), "INVALID_NETWORKING_FILTER");

    [Fact]
    public Task MessagingListTakesNoStatus() => Expect.Failure(() => List(new(_w.A, "CONNECTED", Messaging: true)), "INVALID_NETWORKING_FILTER");

    [Fact]
    public Task KeywordAboveTwoHundredCharactersIsRejected() => Expect.Failure(() => List(new(_w.A, Keyword: new string('a', 201))), "INVALID_NETWORKING_FILTER");

    [Fact]
    public Task OtherCompanyIsRefused() => Expect.Failure(() => List(new(_w.B)), "BUSINESS_NEED_OWNER_REQUIRED");
}
