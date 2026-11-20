using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineBusinessIntroduction;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.DeclineBusinessIntroduction;

public sealed class DeclineBusinessIntroductionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Guid IntroductionToB()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _w.A, _w.B, null, "Hai bên cùng ngành", TestData.T0);
        _w.Networking.Introductions.Add(intro);
        _w.ActAs(_w.B);
        return intro.IntroductionId;
    }

    [Fact]
    public async Task RecipientDeclines()
    {
        var id = IntroductionToB();

        var view = await new DeclineBusinessIntroductionCommandHandler(_w.Actions()).Handle(new(_w.B, id), default);

        Assert.Equal("DECLINED", view.Status);
        Assert.Single(_w.Outbox.Messages);
        Assert.Empty(_w.Networking.Connections);
    }

    [Fact]
    public Task SenderCannotDeclineForRecipient()
    {
        var id = IntroductionToB();
        _w.ActAs(_w.A);
        return Expect.Failure(() => new DeclineBusinessIntroductionCommandHandler(_w.Actions()).Handle(new(_w.A, id), default), "INTRODUCTION_NOT_FOUND");
    }
}
