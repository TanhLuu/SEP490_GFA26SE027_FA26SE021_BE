using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineBusinessIntroduction;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands.DeclineBusinessIntroduction;

/// <summary>
/// Only the introduced recipient company can decline a SENT introduction. Declining moves it to DECLINED and
/// publishes an event; outsiders, inactive recipients and already-answered introductions are rejected.
/// </summary>
[Trait("Scope", "Core")]
public sealed class DeclineBusinessIntroductionCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private BusinessIntroduction Introduction()
    {
        var introduction = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _w.A, _w.B, null, "msg", TestData.T0);
        _w.Networking.Add(introduction);
        return introduction;
    }

    private Task<IntroductionView> Decline(BusinessIntroduction introduction, Guid? company = null) =>
        new DeclineBusinessIntroductionCommandHandler(_w.Actions())
            .Handle(new DeclineBusinessIntroductionCommand(company ?? _w.B, introduction.IntroductionId), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RecipientDeclinesSentIntroduction()
    {
        var introduction = Introduction();
        _w.ActAs(_w.B);

        var view = await Decline(introduction);

        Assert.Equal(("DECLINED", _w.B), (view.Status, introduction.ToCompanyId));
        Assert.Equal(IntroductionStatus.DECLINED, introduction.Status);
        Assert.Contains("BizConnect.B2BNetworking.BusinessIntroductionResponded.v1", _w.Outbox.Types);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ActorOutsideRecipientCompanyCannotDecline()
    {
        var introduction = Introduction();
        var outsider = Guid.NewGuid();
        _w.ActAs(outsider);

        await Expect.Failure(() => Decline(introduction, company: _w.B), "BUSINESS_NEED_OWNER_REQUIRED", 403);

        Assert.Equal(IntroductionStatus.SENT, introduction.Status);
        Assert.Empty(_w.Outbox.Messages);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task AlreadyAcceptedIntroductionCannotBeDeclined()
    {
        var introduction = Introduction();
        _w.ActAs(_w.B);
        introduction.Respond(_w.B, true);

        await Expect.Failure(() => Decline(introduction), "INTRODUCTION_STATE_CONFLICT", 409);

        Assert.Equal(IntroductionStatus.ACCEPTED, introduction.Status);
        Assert.Empty(_w.Outbox.Messages);
    }
}
