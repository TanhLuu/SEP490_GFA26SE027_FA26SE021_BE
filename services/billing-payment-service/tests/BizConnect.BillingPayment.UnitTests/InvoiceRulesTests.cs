using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class InvoiceRulesTests
{
    [Fact]
    public void PastDueTimestamp_DoesNotCreateDebtStatusOrAllowManualSettlement()
    {
        var draft = Draft(Now.AddDays(-30));
        InvoiceRules.Transition(draft.Invoice, InvoiceStatus.ISSUED, 0, Now, ActorType.SYSTEM, null, null);
        Assert.Equal(InvoiceStatus.ISSUED, draft.Invoice.Status);
        Assert.True(BizConnect.BillingPayment.Application.Payments.PaymentRules.Collectible(draft.Invoice.Status));
        foreach (var target in new[] { InvoiceStatus.PAID, (InvoiceStatus)99 })
            Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Transition(draft.Invoice, target, 0,
                Now.AddDays(10), ActorType.ACCOUNT, Guid.NewGuid(), null));
        Assert.Equal(InvoiceStatus.ISSUED, draft.Invoice.Status);
        Assert.Equal(0, draft.Invoice.PaidAmount);
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 3, 12, 0, 0, TimeSpan.Zero);
    private static InvoiceDraft Draft(DateTimeOffset? due = null) => InvoiceRules.CreateDraft(InvoiceSourceType.MEMBERSHIP_FEE,
        Guid.NewGuid(), new(Guid.Parse("51050000-0000-0000-0000-000000001001"), PayerType.COMPANY, Guid.NewGuid(), PayeeType.TENANT,
            Guid.Parse("51050000-0000-0000-0000-000000001001")),
        [new("Membership Fee snapshot", 1, 500000m, "CHARGE_RULE", Guid.NewGuid())], due, Now, ActorType.SYSTEM, null);
    /* Named assertion step retained by RiskWorkflows.cs. */
    /* Named assertion step retained by RiskWorkflows.cs. */
    /* Named assertion step retained by RiskWorkflows.cs. */
}
