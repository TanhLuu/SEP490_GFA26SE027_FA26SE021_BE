using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.IntegrationEvents;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using MembershipInvoice = BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.MembershipFeeInvoices.Commands.Create;

/// <summary>
/// Company Membership turns one fee obligation into exactly one issued invoice, priced from the package version it sends.
/// A retry returns the original snapshot and never re-prices it.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateCommandHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _company = Guid.NewGuid();
    private readonly Guid _obligation = Guid.NewGuid();
    private readonly Guid _version = Guid.NewGuid();
    private readonly Ledger _ledger = new();

    private MembershipFeeInvoiceRequestV1 Request(decimal? amount = 1200000m, decimal? discount = null, string? cycle = "YEARLY", bool versioned = true) => new()
    {
        MembershipFeeObligationId = _obligation, TenantId = _tenant, CompanyId = _company, MembershipPackageId = Guid.NewGuid(), DueAt = TestData.T0.AddDays(7),
        PackageVersionId = versioned ? _version : null, Amount = amount, BillingCycle = cycle, PackageName = "Gói Vàng",
        DiscountAmount = discount, DiscountDescription = discount is null ? null : "Ưu đãi hội viên mới", PromotionId = discount is null ? null : Guid.NewGuid()
    };

    private Task<MembershipFeeInvoiceOutcome> Create(MembershipFeeInvoiceRequestV1 request, BillingServiceActor? caller = null) =>
        new MembershipInvoice.CreateCommandHandler(_ledger, _ledger, caller ?? Services.Membership(_tenant), new FixedClock())
            .Handle(new MembershipInvoice.CreateCommand(request), default);

    private async Task Refused(MembershipFeeInvoiceRequestV1 request, string code, BillingServiceActor? caller = null)
    {
        await Expect.Failure(() => Create(request, caller), code);
        Assert.Empty(_ledger.Invoices);
        Assert.Equal(0, _ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task IssuesDiscountedYearlyFee()
    {
        var outcome = await Create(Request(discount: 200000m));

        Assert.True(outcome.Created);
        var invoice = outcome.Invoice;
        Assert.Equal((InvoiceStatus.ISSUED, 1200000m, 200000m, 1000000m), (invoice.Status, invoice.Subtotal, invoice.DiscountAmount, invoice.TotalAmount));
        Assert.Equal((PayerType.COMPANY, _company, PayeeType.TENANT, (Guid?)_tenant), (invoice.PayerType, invoice.PayerId, invoice.PayeeType, invoice.PayeeId));
        Assert.Equal("Phí hội viên: Gói Vàng (theo năm)", invoice.Description);
        // Initial issuance carries exactly one source-specific event.
        Assert.Equal(InvoiceEvents.MembershipIssued, Assert.Single(_ledger.Events).EventType);
        Assert.Equal(1, _ledger.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RetryReturnsTheOriginalInvoice()
    {
        var request = Request();
        var first = await Create(request);

        var again = await Create(request);

        Assert.False(again.Created);
        Assert.Equal(first.Invoice.InvoiceId, again.Invoice.InvoiceId);
        Assert.Single(_ledger.Invoices);
        Assert.Single(_ledger.Events);
        Assert.Equal(1, _ledger.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RetryWithAnotherPriceIsAConflict()
    {
        await Create(Request());

        await Expect.Failure(() => Create(Request(amount: 1500000m)), "SOURCE_IDEMPOTENCY_CONFLICT");

        Assert.Equal(1200000m, Assert.Single(_ledger.Invoices.Values).TotalAmount);
    }

    [Trait("Type", "A")]
    [Theory]
    [InlineData("version")]
    [InlineData("amount")]
    [InlineData("cycle")]
    public Task PriceSnapshotMustBeComplete(string missing) =>
        Refused(missing switch
        {
            "version" => Request(versioned: false),
            "amount" => Request(amount: 0m),
            _ => Request(cycle: "WEEKLY")
        }, "INVALID_MEMBERSHIP_PACKAGE_PRICE");
}
