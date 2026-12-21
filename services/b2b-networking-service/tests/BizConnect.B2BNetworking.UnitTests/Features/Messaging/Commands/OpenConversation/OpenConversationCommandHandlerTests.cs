using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Commands.OpenConversation;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Commands.OpenConversation;

/// <summary>
/// A connected company pair has exactly one conversation, opened for either participant and silently reopened
/// when closed. Pending/closed connections, unknown connections and companies outside the pair cannot open one.
/// </summary>
[Trait("Scope", "Core")]
public sealed class OpenConversationCommandHandlerTests
{
    private readonly NetworkWorld _w = new();

    private Task<ConversationView> Open(Guid connectionId, Guid? company = null, TestActor? actor = null) =>
        new OpenConversationCommandHandler(actor ?? _w.Actor, _w.Messaging, _w.Networking, _w.Work, _w.Clock)
            .Handle(new OpenConversationCommand(company ?? _w.A, connectionId), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ConnectedPairOpensOneActiveConversation()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);

        var view = await Open(connection.ConnectionId);

        var pair = CompanyPairRules.Create(_w.A, _w.B);
        Assert.Equal((connection.ConnectionId, pair.CompanyAId, pair.CompanyBId, "ACTIVE"),
            (view.ConnectionId, view.CompanyAId, view.CompanyBId, view.Status));
        Assert.Equal(view.ConversationId, Assert.Single(_w.Messaging.Conversations).ConversationId);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task PendingConnectionCannotOpenConversation()
    {
        var connection = _w.Connection();

        await Expect.Failure(() => Open(connection.ConnectionId), "CONNECTION_NOT_CONNECTED", 409);

        Assert.Empty(_w.Messaging.Conversations);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CompanyOutsidePairCannotOpenConversation()
    {
        var connection = _w.Connection(ConnectionStatus.CONNECTED);
        var outsider = Guid.NewGuid();
        _w.Actor = TestActor.Owner(outsider);

        await Expect.Failure(() => Open(connection.ConnectionId, company: outsider), "CONNECTION_NOT_FOUND", 404);

        Assert.Empty(_w.Messaging.Conversations);
    }
}
