using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.OpenConversation;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptBusinessIntroduction;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineBusinessIntroduction;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.AcceptBusinessIntroduction;

public sealed class AcceptBusinessIntroductionCommandHandlerTests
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
    public async Task RecipientAccepts()
    {
        var id = IntroductionToB();

        var view = await new AcceptBusinessIntroductionCommandHandler(_w.Actions()).Handle(new AcceptBusinessIntroductionCommand(_w.B, id), default);

        Assert.Equal("ACCEPTED", view.Status);
        Assert.Single(_w.Outbox.Messages);
    }

    [Fact]
    public Task OnlyRecipientSeesIt()
    {
        var id = IntroductionToB();
        _w.ActAs(_w.A);
        return Expect.Failure(() => new AcceptBusinessIntroductionCommandHandler(_w.Actions()).Handle(new AcceptBusinessIntroductionCommand(_w.A, id), default), "INTRODUCTION_NOT_FOUND");
    }
}
