using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices.Commands.CreateEventFeeInvoice;
using BizConnect.BillingPayment.Application.Features.EventFeeInvoices;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using MembershipInvoice = BizConnect.BillingPayment.Application.Features.MembershipFeeInvoices.Commands.Create;
using PlatformInvoice = BizConnect.BillingPayment.Application.Features.PlatformSubscriptionInvoices.Commands.Create;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.MembershipFeeInvoices.Commands.Create;

public sealed class CreateCommandHandlerTests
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

    [Fact]
    public Task OnlyMembershipServiceIssuesMembershipFees() =>
        Expect.Failure(() => IssueMembership(Membership(), Services.Caller("community-event-service", _tenant, "billing.membership-fee.create")), "MEMBERSHIP_INVOICE_CALLER_FORBIDDEN");

    [Fact]
    public Task PackageVersionIsRequired()
    {
        var legacy = new MembershipFeeInvoiceRequestV1 { MembershipFeeObligationId = _obligation, TenantId = _tenant, CompanyId = _company, MembershipPackageId = _package, DueAt = TestData.T0.AddDays(7) };
        return Expect.Failure(() => IssueMembership(legacy), "INVALID_MEMBERSHIP_PACKAGE_PRICE");
    }

    [Fact]
    public async Task ValidDiscountedMembershipCreatesInvoice()
    {
        var outcome = await IssueMembership(Membership(discount: 200000m));
        Assert.True(outcome.Created);
        Assert.Equal(1000000m, outcome.Invoice.TotalAmount);
    }
}
