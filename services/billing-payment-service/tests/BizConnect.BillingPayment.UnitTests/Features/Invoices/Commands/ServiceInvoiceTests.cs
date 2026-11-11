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

// FN-053-01 Open checkout, create or retry a payment request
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

    [Fact, UnitCase("FN-053-01", "UTCID02", "A", Pre = "Caller is the event service", Input = "membership fee obligation", Return = "Nothing issued",
        Exception = "BillingException 403 MEMBERSHIP_INVOICE_CALLER_FORBIDDEN")]
    public Task FN053_01_UTCID02_OnlyMembershipServiceIssuesMembershipFees() =>
        Expect.Failure(() => IssueMembership(Membership(), Services.Caller("community-event-service", _tenant, "billing.membership-fee.create")), "MEMBERSHIP_INVOICE_CALLER_FORBIDDEN");

    [Fact, UnitCase("FN-053-01", "UTCID03", "A", Pre = "Obligation without package version", Input = "membership fee obligation", Return = "Nothing issued",
        Exception = "BillingException 400 INVALID_MEMBERSHIP_PACKAGE_PRICE")]
    public Task FN053_01_UTCID03_PackageVersionIsRequired()
    {
        var legacy = new MembershipFeeInvoiceRequestV1 { MembershipFeeObligationId = _obligation, TenantId = _tenant, CompanyId = _company, MembershipPackageId = _package, DueAt = TestData.T0.AddDays(7) };
        return Expect.Failure(() => IssueMembership(legacy), "INVALID_MEMBERSHIP_PACKAGE_PRICE");
    }

    [Fact, UnitCase("FN-053-01", "UTCID04", "A", Pre = "Event fee is below 1,000", Input = "paid registration", Return = "Nothing issued", Exception = "BillingException 422 INVALID_EVENT_FEE_PRICE")]
    public Task FN053_01_UTCID04_EventWithoutPrice() => Expect.Failure(
        () => new CreateEventFeeInvoiceCommandHandler(_ledger, _ledger, Services.Events(_tenant), _clock)
            .Handle(new CreateEventFeeInvoiceCommand(new EventFeeInvoiceRequestV1(_tenant, Guid.NewGuid(), Guid.NewGuid(), _company, TestData.T0.AddDays(1), 999m)), default),
        "INVALID_EVENT_FEE_PRICE");

    [Fact, UnitCase("FN-053-01", "UTCID05", "A", Pre = "Platform service", Input = "billing period WEEKLY", Return = "Nothing issued", Exception = "BillingException 400 INVALID_PLATFORM_SUBSCRIPTION_REQUEST")]
    public Task FN053_01_UTCID05_UnknownBillingPeriod() => Expect.Failure(
        () => new PlatformInvoice.CreateCommandHandler(_ledger, _ledger, Services.Platform(_tenant), _clock).Handle(new PlatformInvoice.CreateCommand(
            new PlatformSubscriptionInvoiceRequestV1(Guid.NewGuid(), _tenant, Guid.NewGuid(), 2000000m, "WEEKLY", "INITIAL", TestData.T0.AddDays(7))), default),
        "INVALID_PLATFORM_SUBSCRIPTION_REQUEST");

}
