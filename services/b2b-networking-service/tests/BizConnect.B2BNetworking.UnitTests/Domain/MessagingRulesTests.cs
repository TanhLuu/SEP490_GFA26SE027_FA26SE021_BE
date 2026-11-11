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

    // FN-039-02 Send a message or attachment
    [Fact, UnitCase("FN-039-02", "UTCID01", "N", Pre = "Live conversation", Input = "text 'Xin chào!'", Return = "Message stored")]
    public void FN039_02_UTCID01_SendText() => Assert.Equal("Xin chào!", Text("Xin chào!").Content);

    [Fact, UnitCase("FN-039-02", "UTCID02", "A", Pre = "Live conversation", Input = "blank text", Return = "No message", Exception = "MessagingRuleViolation INVALID_MESSAGE")]
    public void FN039_02_UTCID02_BlankIsRejected() => Assert.Equal("INVALID_MESSAGE", Violation(() => Text("   ")));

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


}
