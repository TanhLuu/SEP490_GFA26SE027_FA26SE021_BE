using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Commands.CreateEventFeeInvoice;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using MembershipInvoice = BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create;
using PlatformInvoice = BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Commands;

// FN-052-04 Issue invoices requested by other services (new)
public sealed class ServiceInvoiceTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _company = Guid.NewGuid();
    private readonly Guid _package = Guid.NewGuid();
    private readonly Guid _obligation = Guid.NewGuid();
    private readonly Ledger _ledger = new();
    private readonly FixedClock _clock = new();

    private MembershipFeeInvoiceRequestV1 Membership(decimal? discount = null) => new()
    {
        MembershipFeeObligationId = _obligation, TenantId = _tenant, CompanyId = _company, MembershipPackageId = _package, DueAt = TestData.T0.AddDays(7),
        PackageVersionId = Guid.NewGuid(), Amount = 1200000m, BillingCycle = "YEARLY", PackageName = "Gói Vàng",
        DiscountAmount = discount, DiscountDescription = discount is null ? null : "Ưu đãi hội viên mới", PromotionId = discount is null ? null : Guid.NewGuid()
    };

    private Task<MembershipFeeInvoiceOutcome> IssueMembership(MembershipFeeInvoiceRequestV1 request, BillingServiceActor? caller = null) =>
        new MembershipInvoice.CreateCommandHandler(_ledger, _ledger, caller ?? Services.Membership(_tenant), _clock).Handle(new MembershipInvoice.CreateCommand(request), default);

    [Fact, UnitCase("FN-052-04", "UTCID01", "N", Pre = "Membership service; package version priced 1,200,000", Input = "membership fee obligation for company C1",
        Return = "Invoice ISSUED to C1 for 1,200,000 described by package name; issued event queued")]
    public async Task FN052_04_UTCID01_IssuesMembershipInvoice()
    {
        var outcome = await IssueMembership(Membership());

        Assert.True(outcome.Created);
        Assert.Equal(InvoiceStatus.ISSUED, outcome.Invoice.Status);
        Assert.Equal(1200000m, outcome.Invoice.TotalAmount);
        Assert.Equal("Phí hội viên: Gói Vàng (theo năm)", outcome.Invoice.Description);
        Assert.Single(_ledger.Events);
    }

    [Fact, UnitCase("FN-052-04", "UTCID02", "N", Pre = "Invoice already issued for the obligation", Input = "same obligation again (retry)", Return = "Same invoice; nothing new created")]
    public async Task FN052_04_UTCID02_RetryReturnsSameInvoice()
    {
        var request = Membership();
        var first = await IssueMembership(request);

        var again = await IssueMembership(request);

        Assert.False(again.Created);
        Assert.Equal(first.Invoice.InvoiceId, again.Invoice.InvoiceId);
        Assert.Single(_ledger.Invoices);
    }

    [Fact, UnitCase("FN-052-04", "UTCID03", "N", Pre = "Promotion of 200,000 on a 1,200,000 package", Input = "obligation with the discount", Return = "Invoice total 1,000,000")]
    public async Task FN052_04_UTCID03_DiscountReducesTotal() => Assert.Equal(1000000m, (await IssueMembership(Membership(200000m))).Invoice.TotalAmount);

    [Fact, UnitCase("FN-052-04", "UTCID04", "A", Pre = "Caller is the event service", Input = "membership fee obligation", Return = "Nothing issued",
        Exception = "BillingException 403 MEMBERSHIP_INVOICE_CALLER_FORBIDDEN")]
    public Task FN052_04_UTCID04_OnlyMembershipServiceIssuesMembershipFees() =>
        Expect.Failure(() => IssueMembership(Membership(), Services.Caller("community-event-service", _tenant, "billing.membership-fee.create")), "MEMBERSHIP_INVOICE_CALLER_FORBIDDEN");

    [Fact, UnitCase("FN-052-04", "UTCID05", "A", Pre = "Obligation without package version", Input = "membership fee obligation", Return = "Nothing issued",
        Exception = "BillingException 400 INVALID_MEMBERSHIP_PACKAGE_PRICE")]
    public Task FN052_04_UTCID05_PackageVersionIsRequired()
    {
        var legacy = new MembershipFeeInvoiceRequestV1 { MembershipFeeObligationId = _obligation, TenantId = _tenant, CompanyId = _company, MembershipPackageId = _package, DueAt = TestData.T0.AddDays(7) };
        return Expect.Failure(() => IssueMembership(legacy), "INVALID_MEMBERSHIP_PACKAGE_PRICE");
    }

    [Fact, UnitCase("FN-052-04", "UTCID06", "N", Pre = "Event priced 300,000 by the association", Input = "paid registration of company C1", Return = "Event fee invoice ISSUED for 300,000")]
    public async Task FN052_04_UTCID06_IssuesEventFeeInvoice()
    {
        var eventId = Guid.NewGuid();

        var outcome = await new CreateEventFeeInvoiceCommandHandler(_ledger, _ledger, Services.Events(_tenant), _clock)
            .Handle(new CreateEventFeeInvoiceCommand(new EventFeeInvoiceRequestV1(_tenant, eventId, Guid.NewGuid(), _company, TestData.T0.AddDays(1), 300000m)), default);

        Assert.Equal(300000m, outcome.Invoice.TotalAmount);
        Assert.Equal("EVENT", outcome.Invoice.PriceSourceType);
        Assert.Equal(eventId, outcome.Invoice.PriceSourceId);
        Assert.Equal(InvoiceStatus.ISSUED, outcome.Invoice.Status);
    }

    [Fact, UnitCase("FN-052-04", "UTCID07", "A", Pre = "Event fee is below 1,000", Input = "paid registration", Return = "Nothing issued", Exception = "BillingException 422 INVALID_EVENT_FEE_PRICE")]
    public Task FN052_04_UTCID07_EventWithoutPrice() => Expect.Failure(
        () => new CreateEventFeeInvoiceCommandHandler(_ledger, _ledger, Services.Events(_tenant), _clock)
            .Handle(new CreateEventFeeInvoiceCommand(new EventFeeInvoiceRequestV1(_tenant, Guid.NewGuid(), Guid.NewGuid(), _company, TestData.T0.AddDays(1), 999m)), default),
        "INVALID_EVENT_FEE_PRICE");

    [Fact, UnitCase("FN-052-04", "UTCID08", "N", Pre = "Platform service; plan 2,000,000/year", Input = "initial subscription of association T1", Return = "Invoice ISSUED to T1, payable to the platform")]
    public async Task FN052_04_UTCID08_IssuesPlatformInvoice()
    {
        var outcome = await new PlatformInvoice.CreateCommandHandler(_ledger, _ledger, Services.Platform(_tenant), _clock).Handle(new PlatformInvoice.CreateCommand(
            new PlatformSubscriptionInvoiceRequestV1(Guid.NewGuid(), _tenant, Guid.NewGuid(), 2000000m, "YEARLY", "INITIAL", TestData.T0.AddDays(7))), default);

        Assert.Equal(PayeeType.PLATFORM, _ledger.Invoices[outcome.Invoice.InvoiceId].PayeeType);
        Assert.Equal(2000000m, outcome.Invoice.TotalAmount);
    }

    [Fact, UnitCase("FN-052-04", "UTCID09", "A", Pre = "Platform service", Input = "billing period WEEKLY", Return = "Nothing issued", Exception = "BillingException 400 INVALID_PLATFORM_SUBSCRIPTION_REQUEST")]
    public Task FN052_04_UTCID09_UnknownBillingPeriod() => Expect.Failure(
        () => new PlatformInvoice.CreateCommandHandler(_ledger, _ledger, Services.Platform(_tenant), _clock).Handle(new PlatformInvoice.CreateCommand(
            new PlatformSubscriptionInvoiceRequestV1(Guid.NewGuid(), _tenant, Guid.NewGuid(), 2000000m, "WEEKLY", "INITIAL", TestData.T0.AddDays(7))), default),
        "INVALID_PLATFORM_SUBSCRIPTION_REQUEST");

    [Fact, UnitCase("FN-052-04", "UTCID10", "A", Pre = "Caller is the membership service", Input = "event fee registration", Return = "Nothing issued", Exception = "BillingException 403 EVENT_FEE_CALLER_FORBIDDEN")]
    public Task FN052_04_UTCID10_OnlyEventServiceIssuesEventFees() => Expect.Failure(
        () => new CreateEventFeeInvoiceCommandHandler(_ledger, _ledger, Services.Caller("company-membership-service", _tenant, "billing.event-fee.create"), _clock)
            .Handle(new CreateEventFeeInvoiceCommand(new EventFeeInvoiceRequestV1(_tenant, Guid.NewGuid(), Guid.NewGuid(), _company, TestData.T0.AddDays(1), 300000m)), default),
        "EVENT_FEE_CALLER_FORBIDDEN");
}
