using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetIntroductions;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Queries.GetIntroductions;

public sealed class GetIntroductionsQueryHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<PagedResult<IntroductionView>> List(string? status = null) =>
        new GetIntroductionsQueryHandler(_w.Actor, _w.Networking).Handle(new(_w.A, status), default);

    [Fact]
    public async Task ListsIntroductionsByStatus()
    {
        _w.Networking.Introductions.Add(BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _w.B, _w.A, null, null, TestData.T0));

        Assert.Single((await List("SENT")).Items);
        Assert.Empty((await List("ACCEPTED")).Items);
    }

    [Fact]
    public Task ConnectionStatusIsNotAnIntroductionStatus() => Expect.Failure(() => List("CONNECTED"), "INVALID_NETWORKING_FILTER");
}
