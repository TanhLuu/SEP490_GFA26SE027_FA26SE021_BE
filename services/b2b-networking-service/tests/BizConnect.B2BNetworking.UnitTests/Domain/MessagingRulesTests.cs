using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Domain;

public sealed class MessagingRulesTests
{
    private static readonly DateTimeOffset T0 = TestData.T0;
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();

    private static string Violation(Action action) => Assert.Throws<MessagingRuleViolation>(action).Message;

    private Connection Connected()
    {
        var c = ConnectionRules.Request(_a, _b, T0);
        c.Transition(_b, ConnectionStatus.CONNECTED, 0, T0);
        return c;
    }

    private Message Text(string content) => MessageRules.Send(Guid.NewGuid(), Guid.NewGuid(), _a, "TEXT", content, 0, 10000, T0);

    // FN-039-01 Open a conversation and read messages
    [Fact, UnitCase("FN-039-01", "UTCID01", "N", Pre = "A and B CONNECTED", Input = "A opens the conversation", Return = "Conversation ACTIVE for that connection")]
    public void FN039_01_UTCID01_ConnectedCompaniesCanTalk()
    {
        var connection = Connected();

        var conversation = ConversationRules.Open(connection, _a, T0);

        Assert.Equal(ConversationStatus.ACTIVE, conversation.Status);
        Assert.Equal(connection.ConnectionId, conversation.ConnectionId);
    }

    [Fact, UnitCase("FN-039-01", "UTCID02", "A", Pre = "A and B CONNECTED", Input = "company C opens their conversation", Return = "Refused",
        Exception = "MessagingRuleViolation CONVERSATION_PARTICIPANT_REQUIRED")]
    public void FN039_01_UTCID02_OutsiderCannotOpen() =>
        Assert.Equal("CONVERSATION_PARTICIPANT_REQUIRED", Violation(() => ConversationRules.Open(Connected(), Guid.NewGuid(), T0)));

    [Fact, UnitCase("FN-039-01", "UTCID03", "A", Pre = "Request still PENDING", Input = "A opens the conversation", Return = "Refused",
        Exception = "MessagingRuleViolation CONNECTION_NOT_CONNECTED")]
    public void FN039_01_UTCID03_PendingCannotTalk() =>
        Assert.Equal("CONNECTION_NOT_CONNECTED", Violation(() => ConversationRules.Open(ConnectionRules.Request(_a, _b, T0), _a, T0)));

    // FN-039-02 Send a message or attachment
    [Fact, UnitCase("FN-039-02", "UTCID01", "N", Pre = "Live conversation", Input = "text 'Xin chào!'", Return = "Message stored")]
    public void FN039_02_UTCID01_SendText() => Assert.Equal("Xin chào!", Text("Xin chào!").Content);

    [Fact, UnitCase("FN-039-02", "UTCID02", "A", Pre = "Live conversation", Input = "blank text", Return = "No message", Exception = "MessagingRuleViolation INVALID_MESSAGE")]
    public void FN039_02_UTCID02_BlankIsRejected() => Assert.Equal("INVALID_MESSAGE", Violation(() => Text("   ")));

    [Fact, UnitCase("FN-039-02", "UTCID03", "B", Pre = "Max 10,000 characters", Input = "text of 10,001 characters", Return = "No message", Exception = "MessagingRuleViolation INVALID_MESSAGE")]
    public void FN039_02_UTCID03_TextOver10000IsRejected() => Assert.Equal("INVALID_MESSAGE", Violation(() => Text(new string('a', 10001))));

    [Fact, UnitCase("FN-039-02", "UTCID04", "A", Pre = "Connection BLOCKED", Input = "send a message", Return = "Refused", Exception = "MessagingRuleViolation MESSAGING_RELATIONSHIP_NOT_ACTIVE")]
    public void FN039_02_UTCID04_BlockedCannotTalk() =>
        Assert.Equal("MESSAGING_RELATIONSHIP_NOT_ACTIVE", Violation(() => MessagingPolicy.RequireLive(ConversationStatus.ACTIVE, ConnectionStatus.BLOCKED)));

    // FN-039-03 View read status and unread count
    [Fact, UnitCase("FN-039-03", "UTCID01", "N", Pre = "Message from A to B", Input = "B receives, then reads 3 minutes later", Return = "Delivered T0; read T0+3m")]
    public void FN039_03_UTCID01_DeliveredThenRead()
    {
        var receipt = MessageReceiptRules.Create(Guid.NewGuid(), Guid.NewGuid());
        receipt.Acknowledge(false, T0);
        receipt.Acknowledge(true, T0.AddMinutes(3));

        Assert.Equal(T0, receipt.DeliveredAt);
        Assert.Equal(T0.AddMinutes(3), receipt.ReadAt);
    }

    [Fact, UnitCase("FN-039-03", "UTCID02", "B", Pre = "Message read at T0", Input = "read again at T0+5m", Return = "Read time stays T0")]
    public void FN039_03_UTCID02_FirstReadIsKept()
    {
        var receipt = MessageReceiptRules.Create(Guid.NewGuid(), Guid.NewGuid());
        receipt.Acknowledge(true, T0);
        receipt.Acknowledge(true, T0.AddMinutes(5));

        Assert.Equal(T0, receipt.ReadAt);
    }

    [Fact, UnitCase("FN-039-03", "UTCID03", "N", Pre = "Own and partner messages, none read", Input = "count unread", Return = "Only the partner's message is unread")]
    public void FN039_03_UTCID03_OwnMessagesAreNeverUnread()
    {
        Assert.False(MessagingPolicy.IsUnread(_a, _a, null));
        Assert.True(MessagingPolicy.IsUnread(_a, _b, null));
    }
}
