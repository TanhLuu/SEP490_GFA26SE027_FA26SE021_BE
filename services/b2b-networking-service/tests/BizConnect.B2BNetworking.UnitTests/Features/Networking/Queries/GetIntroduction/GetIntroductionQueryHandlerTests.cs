using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Queries.GetIntroduction;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Queries.GetIntroduction;

public sealed class GetIntroductionQueryHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<IntroductionView> Get(Guid id) => new GetIntroductionQueryHandler(_w.Actor, _w.Networking).Handle(new(_w.A, id), default);

    [Fact]
    public async Task IntroducedCompanyReadsIntroduction()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _w.B, _w.A, null, "Hai bên cùng ngành", TestData.T0);
        _w.Networking.Introductions.Add(intro);

        Assert.Equal(intro.IntroductionId, (await Get(intro.IntroductionId)).IntroductionId);
    }

    [Fact]
    public Task IntroductionBetweenOtherCompaniesIsHidden()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _w.B, Guid.NewGuid(), null, null, TestData.T0);
        _w.Networking.Introductions.Add(intro);
        return Expect.Failure(() => Get(intro.IntroductionId), "INTRODUCTION_NOT_FOUND");
    }
}
