using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.OpenConversation;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptBusinessIntroduction;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineBusinessIntroduction;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Networking.Commands;

public sealed class IntroductionAndConversationTests
{
    private readonly NetworkWorld _w = new();

    private Guid IntroductionToB()
    {
        var intro = BusinessIntroductionRules.Send("BUSINESS", Guid.NewGuid(), _w.A, _w.B, null, "Hai bên cùng ngành", TestData.T0);
        _w.Networking.Introductions.Add(intro);
        _w.ActAs(_w.B);
        return intro.IntroductionId;
    }

    // FN-037-02 View and accept/decline introductions
    [Fact, UnitCase("FN-037-02", "UTCID01", "N", Pre = "Introduction SENT to B", Input = "B accepts", Return = "ACCEPTED; event queued")]
    public async Task FN037_02_UTCID01_RecipientAccepts()
    {
        var id = IntroductionToB();

        var view = await new AcceptBusinessIntroductionCommandHandler(_w.Actions()).Handle(new AcceptBusinessIntroductionCommand(_w.B, id), default);

        Assert.Equal("ACCEPTED", view.Status);
        Assert.Single(_w.Outbox.Messages);
    }

    [Fact, UnitCase("FN-037-02", "UTCID02", "A", Pre = "Introduction was sent to B", Input = "A tries to accept it", Return = "Not found", Exception = "RequestFailure 404 INTRODUCTION_NOT_FOUND")]
    public Task FN037_02_UTCID02_OnlyRecipientSeesIt()
    {
        var id = IntroductionToB();
        _w.ActAs(_w.A);
        return Expect.Failure(() => new AcceptBusinessIntroductionCommandHandler(_w.Actions()).Handle(new AcceptBusinessIntroductionCommand(_w.A, id), default), "INTRODUCTION_NOT_FOUND");
    }

    // FN-039-01 Open a conversation and read messages
    [Fact, UnitCase("FN-039-01", "UTCID01", "N", Pre = "A and B CONNECTED, no conversation yet", Input = "A opens the conversation", Return = "Conversation created for the connection")]
    public async Task FN039_01_UTCID01_OpensConversation()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);

        await new OpenConversationCommandHandler(_w.Actor, _w.Messaging, _w.Networking, _w.Work, _w.Clock).Handle(new OpenConversationCommand(_w.A, c.ConnectionId), default);

        Assert.Equal(c.ConnectionId, Assert.Single(_w.Messaging.Conversations).ConnectionId);
    }

    [Fact, UnitCase("FN-039-01", "UTCID02", "A", Pre = "Request still PENDING", Input = "A opens the conversation", Return = "Refused", Exception = "RequestFailure 409 CONNECTION_NOT_CONNECTED")]
    public Task FN039_01_UTCID02_PendingCannotTalk()
    {
        var c = _w.Connection();
        return Expect.Failure(() => new OpenConversationCommandHandler(_w.Actor, _w.Messaging, _w.Networking, _w.Work, _w.Clock)
            .Handle(new OpenConversationCommand(_w.A, c.ConnectionId), default), "CONNECTION_NOT_CONNECTED");
    }
}
