using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Domain.Policies;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class InvoiceDiscountTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 15, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Tenant = Guid.NewGuid();

    private static InvoiceDraft Draft(InvoiceDiscount? discount) => InvoiceRules.CreateDraft(InvoiceSourceType.MEMBERSHIP_FEE,
        Guid.NewGuid(), new(Tenant, PayerType.COMPANY, Guid.NewGuid(), PayeeType.TENANT, Tenant),
        [new("Membership Fee snapshot", 1, 1_000_000m, "MEMBERSHIP_PACKAGE_VERSION", Guid.NewGuid())], Now.AddDays(7), Now,
        ActorType.SYSTEM, null, discount);

    [Fact]
    public void Discount_reduces_the_total_and_keeps_the_subtotal_and_snapshot()
    {
        var promotion = Guid.NewGuid();
        var draft = Draft(new(200_000m, "Khuyến mãi tháng 11", promotion));
        Assert.Equal((1_000_000m, 200_000m, 800_000m), (draft.Invoice.Subtotal, draft.Invoice.DiscountAmount, draft.Invoice.TotalAmount));
        Assert.Equal(("Khuyến mãi tháng 11", (Guid?)promotion), (draft.Invoice.DiscountDescription, draft.Invoice.DiscountSourceId));
        InvoiceRules.ValidateDraftForIssue(draft.Invoice, draft.Lines);
        var plain = Draft(null);
        Assert.Equal((0m, (string?)null, plain.Invoice.Subtotal), (plain.Invoice.DiscountAmount, plain.Invoice.DiscountDescription, plain.Invoice.TotalAmount));
    }

    [Theory]
    [InlineData(1_000_000)]
    [InlineData(1_500_000)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(10.001)]
    public void Discount_must_leave_something_to_pay_and_be_a_money_amount(decimal amount)
        => Assert.Equal("INVALID_INVOICE_DISCOUNT",
            Assert.Throws<InvoicePolicyException>(() => Draft(new(amount, "Khuyến mãi", Guid.NewGuid()))).Code);

    [Fact]
    public void Discount_needs_a_name_and_a_source()
    {
        Assert.Throws<InvoicePolicyException>(() => Draft(new(1000m, " ", Guid.NewGuid())));
        Assert.Throws<InvoicePolicyException>(() => Draft(new(1000m, new string('x', 201), Guid.NewGuid())));
        Assert.Throws<InvoicePolicyException>(() => Draft(new(1000m, "Khuyến mãi", Guid.Empty)));
    }

    [Fact]
    public void Issue_check_detects_a_total_that_ignores_the_discount()
    {
        var draft = Draft(new(200_000m, "Khuyến mãi", Guid.NewGuid()));
        draft.Invoice.TotalAmount = draft.Invoice.Subtotal;
        Assert.Equal("INVOICE_TOTAL_INVARIANT_VIOLATION",
            Assert.Throws<InvoicePolicyException>(() => InvoiceRules.ValidateDraftForIssue(draft.Invoice, draft.Lines)).Code);
    }
}
