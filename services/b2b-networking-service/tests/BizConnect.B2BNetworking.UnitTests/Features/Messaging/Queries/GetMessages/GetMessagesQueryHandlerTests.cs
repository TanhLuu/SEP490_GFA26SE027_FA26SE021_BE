using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Messaging;
using BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetMessages;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Messaging.Queries.GetMessages;

/// <summary>
/// Conversation messages are readable only by the owner of a participating company and are filtered per
/// account by that account's immutable history-clear boundary; the other participant's history remains intact.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetMessagesQueryHandlerTests
{
    private readonly MessagingWorld _w = new();

    private Task<PagedResult<MessageView>> List(Guid? conversation = null, int page = 1, int size = 20, Guid? company = null) =>
        new GetMessagesQueryHandler(_w.Network.Actor, _w.Network.Messaging)
            .Handle(new(company ?? _w.Network.A, conversation ?? _w.Conversation.ConversationId, page, size), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ListsConversationMessagesForParticipant()
    {
        var first = _w.Sent(_w.Network.A);
        var second = _w.Sent(_w.Network.B);

        var page = await List();

        Assert.Equal(2, page.TotalCount);
        Assert.Equal(new[] { first.MessageId, second.MessageId }.OrderBy(x => x), page.Items.Select(x => x.MessageId).OrderBy(x => x));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task ClearBoundaryHidesEarlierMessagesOnlyForThatAccount()
    {
        var first = _w.SentBy(_w.Network.B, Guid.NewGuid());
        var second = _w.SentBy(_w.Network.A, _w.Network.Actor.AccountId!.Value);
        _w.Network.Messaging.Add(new ConversationHistoryClear
        {
            RequestId = Guid.NewGuid(), ConversationId = _w.Conversation.ConversationId,
            AccountId = _w.Network.Actor.AccountId!.Value, ThroughSequence = first.Sequence, ClearedAt = TestData.T0
        });

        var mine = await List();
        _w.Network.ActAs(_w.Network.B);
        var partner = await List(company: _w.Network.B);

        Assert.Equal(second.MessageId, Assert.Single(mine.Items).MessageId);
        Assert.Equal(2, partner.TotalCount);
        Assert.Equal(2, _w.Network.Messaging.Messages.Count);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task CompanyOutsideConversationCannotReadMessages()
    {
        _w.Sent(_w.Network.B);
        _w.Network.ActAs(Guid.NewGuid());

        await Expect.Failure(() => List(company: _w.Network.Actor.CompanyId), "CONVERSATION_NOT_FOUND", 404);
    }
}
