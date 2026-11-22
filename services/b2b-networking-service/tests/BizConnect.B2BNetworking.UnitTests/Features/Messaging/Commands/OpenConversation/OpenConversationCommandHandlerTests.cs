using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.OpenConversation;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.AcceptBusinessIntroduction;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.DeclineBusinessIntroduction;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands.OpenConversation;

public sealed class OpenConversationCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    [Fact]
    public async Task OpensConversation()
    {
        var c = _w.Connection(ConnectionStatus.CONNECTED);

        await new OpenConversationCommandHandler(_w.Actor, _w.Messaging, _w.Networking, _w.Work, _w.Clock).Handle(new OpenConversationCommand(_w.A, c.ConnectionId), default);

        Assert.Equal(c.ConnectionId, Assert.Single(_w.Messaging.Conversations).ConnectionId);
    }

    [Fact]
    public Task PendingCannotTalk()
    {
        var c = _w.Connection();
        return Expect.Failure(() => new OpenConversationCommandHandler(_w.Actor, _w.Messaging, _w.Networking, _w.Work, _w.Clock)
            .Handle(new OpenConversationCommand(_w.A, c.ConnectionId), default), "CONNECTION_NOT_CONNECTED");
    }
}
