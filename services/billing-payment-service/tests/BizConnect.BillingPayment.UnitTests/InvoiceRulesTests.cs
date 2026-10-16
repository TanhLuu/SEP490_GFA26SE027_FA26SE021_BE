using BizConnect.BillingPayment.Domain.Entities;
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
        foreach (var target in new[] { InvoiceStatus.PAID, InvoiceStatus.PARTIALLY_PAID, (InvoiceStatus)99 })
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
    internal void PartyAndSnapshotRules_EnforceAllThreeProductFlowsAndServerTotals()
    {
        var tenant = Guid.NewGuid(); var company = Guid.NewGuid();
        InvoiceRules.Parties(InvoiceSourceType.PLATFORM_SUBSCRIPTION, new(tenant, PayerType.TENANT, tenant, PayeeType.PLATFORM, null));
        foreach (var source in new[] { InvoiceSourceType.MEMBERSHIP_FEE, InvoiceSourceType.EVENT_FEE })
        {
            InvoiceRules.Parties(source, new(tenant, PayerType.COMPANY, company, PayeeType.TENANT, tenant));
            Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Parties(source, new(tenant, PayerType.TENANT, tenant, PayeeType.PLATFORM, null)));
            Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Parties(source, new(tenant, PayerType.COMPANY, company, PayeeType.TENANT, Guid.NewGuid())));
        }
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Parties((InvoiceSourceType)99, new(tenant, PayerType.COMPANY, company, PayeeType.TENANT, tenant)));
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Parties(InvoiceSourceType.PLATFORM_SUBSCRIPTION, new(tenant, PayerType.TENANT, company, PayeeType.PLATFORM, null)));
        var draft = Draft(); Assert.Equal(InvoiceStatus.DRAFT, draft.Invoice.Status); Assert.Equal(500000m, draft.Invoice.TotalAmount);
        Assert.Equal(draft.Invoice.Subtotal, draft.Invoice.TotalAmount); Assert.Equal(0m, draft.Invoice.PaidAmount);
        Assert.Null(draft.InitialHistory.FromStatus); Assert.Equal(InvoiceStatus.DRAFT, draft.InitialHistory.ToStatus);
        Assert.StartsWith("INV-20261003-", draft.Invoice.InvoiceNumber); Assert.True(draft.Invoice.InvoiceNumber.Length <= 80);
        Assert.NotEqual(draft.Invoice.InvoiceNumber, Draft().Invoice.InvoiceNumber);
        var lines = draft.Lines.ToArray(); lines[0].Amount += 1;
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.SetDraftTotals(draft.Invoice, lines));
        Assert.Equal(25m, InvoiceRules.LineAmount(2.5m, 10m));
        foreach (var quantity in new[] { 0m, -1m, 1.00001m })
            Assert.Throws<InvoicePolicyException>(() => InvoiceRules.LineAmount(quantity, 1));
        foreach (var price in new[] { -1m, 1.001m, decimal.MaxValue })
            Assert.Throws<InvoicePolicyException>(() => InvoiceRules.LineAmount(1, price));
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.LineAmount(1.0001m, 1.01m));
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.CreateDraft(InvoiceSourceType.EVENT_FEE, Guid.NewGuid(),
            new(tenant, PayerType.COMPANY, company, PayeeType.TENANT, tenant), [new("line", 1, 1.001m, "CHARGE_RULE", null)], null, Now, ActorType.SYSTEM, null));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */
    internal void Lifecycle_AllowsOnlyApprovedTransitionsAndProtectsIssuedSnapshots()
    {
        var issued = Draft(Now.AddDays(-1));
        var history = InvoiceRules.Transition(issued.Invoice, InvoiceStatus.ISSUED, 0, Now, ActorType.SYSTEM, null, "Issued");
        Assert.Equal(InvoiceStatus.DRAFT, history.FromStatus); Assert.Equal(Now, issued.Invoice.IssuedAt);
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.SetDraftTotals(issued.Invoice, issued.Lines));
        InvoiceRules.Transition(issued.Invoice, InvoiceStatus.VOID, 0, Now, ActorType.ACCOUNT, Guid.NewGuid(), "Void unpaid");
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Transition(issued.Invoice, InvoiceStatus.ISSUED, 0, Now, ActorType.SYSTEM, null, null));
        var draft = Draft(); InvoiceRules.Transition(draft.Invoice, InvoiceStatus.VOID, 0, Now, ActorType.SYSTEM, null, null);
        var unpaid = Draft(); InvoiceRules.Transition(unpaid.Invoice, InvoiceStatus.ISSUED, 0, Now, ActorType.SYSTEM, null, null);
        InvoiceRules.Transition(unpaid.Invoice, InvoiceStatus.VOID, 0, Now, ActorType.SYSTEM, null, null);
        var paid = Draft(Now.AddDays(-1)); InvoiceRules.Transition(paid.Invoice, InvoiceStatus.ISSUED, 0, Now, ActorType.SYSTEM, null, null);
        paid.Invoice.PaidAmount = 1;
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Transition(paid.Invoice, InvoiceStatus.VOID, 0, Now, ActorType.SYSTEM, null, null));
        paid.Invoice.PaidAmount = paid.Invoice.TotalAmount;
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Transition(paid.Invoice, (InvoiceStatus)99, 0, Now, ActorType.SYSTEM, null, null));
        var future = Draft(Now.AddDays(1)); InvoiceRules.Transition(future.Invoice, InvoiceStatus.ISSUED, 0, Now, ActorType.SYSTEM, null, null);
        foreach (var target in new[] { InvoiceStatus.DRAFT, InvoiceStatus.PAID, InvoiceStatus.PARTIALLY_PAID })
            Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Transition(future.Invoice, target, 0, Now, ActorType.SYSTEM, null, null));
        Assert.Equal("INVOICE_VERSION_CONFLICT", Assert.Throws<InvoicePolicyException>(() =>
            InvoiceRules.Transition(future.Invoice, InvoiceStatus.VOID, 1, Now, ActorType.SYSTEM, null, null)).Code);
        Assert.Throws<InvoicePolicyException>(() => InvoiceRules.Transition(future.Invoice, InvoiceStatus.VOID, 0, Now, ActorType.PROVIDER, null, null));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */
    internal void TimestampAndServiceScope_AreExplicitAndDoNotDependOnCallerHeaders()
    {
        var offset = Now.ToOffset(TimeSpan.FromHours(7)).AddTicks(7);
        Assert.Equal(Now, InvoiceRules.Utc(offset)); Assert.Equal(TimeSpan.Zero, InvoiceRules.Utc(offset).Offset);
        var tenant = Guid.NewGuid(); var actor = new BizConnect.BillingPayment.Application.Invoices.BillingServiceActor();
        Assert.Throws<BizConnect.BillingPayment.Application.Configuration.BillingException>(() => actor.MembershipCaller(tenant));
        actor.SetVerifiedIdentity(new("company-membership-service", tenant, ["billing.membership-fee.create"])); actor.MembershipCaller(tenant);
        Assert.Throws<BizConnect.BillingPayment.Application.Configuration.BillingException>(() => actor.MembershipCaller(Guid.NewGuid()));
        actor.SetVerifiedIdentity(new("untrusted-other-service", null));
        Assert.Throws<BizConnect.BillingPayment.Application.Configuration.BillingException>(() => actor.MembershipCaller(tenant));
    }
}
