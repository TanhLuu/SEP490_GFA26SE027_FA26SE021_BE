using BizConnect.BillingPayment.Application.Common;
using BizConnect.BillingPayment.Application.Features.Invoices;
using BizConnect.BillingPayment.Application.Features.Invoices.Queries.List;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.UnitTests.Common;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests.Features.Invoices.Queries.List;

/// <summary>
/// The list filter is rewritten from the caller's role before the store is asked: a business owner sees only its own
/// payments, staff see only company payments, and the Super Admin sees only platform subscriptions.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ListQueryHandlerTests
{
    private readonly Guid _tenant = Guid.NewGuid();
    private readonly Guid _company = Guid.NewGuid();
    private readonly Ledger _ledger = new();

    private Task<Page<InvoiceResultV1>> List(BillingIdentity who, InvoiceQuery query) =>
        new ListQueryHandler(_ledger, Who.Actor(who)).Handle(new ListQuery(query), default);

    private async Task Refused(BillingIdentity who, InvoiceQuery query, string code)
    {
        await Expect.Failure(() => List(who, query), code);
        // A refused filter never reaches the store.
        Assert.Null(_ledger.LastQuery);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerSeesOnlyOwnInvoices()
    {
        _ledger.Add(Make.Membership(_tenant, _company));
        _ledger.Add(Make.Membership(_tenant, Guid.NewGuid()));

        var page = await List(Who.Owner(_company), new InvoiceQuery { TenantId = _tenant });

        Assert.Equal((PayerType.COMPANY, _company), (_ledger.LastQuery!.PayerType, _ledger.LastQuery.PayerId));
        Assert.Equal(_company, Assert.Single(page.Items).PayerId);
    }

    [Trait("Type", "A")]
    [Fact]
    public Task OwnerCannotReadAnotherPayer() =>
        Refused(Who.Owner(_company), new InvoiceQuery { TenantId = _tenant, PayerId = Guid.NewGuid() }, "INVOICE_READ_FORBIDDEN");

    [Trait("Type", "A")]
    [Fact]
    public Task InvoiceStaffCannotReadThePlatformSubscription() =>
        Refused(Who.InvoiceStaff(_tenant), new InvoiceQuery { TenantId = _tenant, PayerType = PayerType.TENANT }, "INVOICE_READ_FORBIDDEN");

    [Trait("Type", "N")]
    [Fact]
    public async Task SuperAdminListsOnlyPlatformSubscriptions()
    {
        _ledger.Add(Make.Membership(_tenant, _company));
        var platform = _ledger.Add(Make.Platform(_tenant));

        var page = await List(Who.SuperAdmin(), new InvoiceQuery { TenantId = _tenant });

        Assert.Equal(InvoiceSourceType.PLATFORM_SUBSCRIPTION, _ledger.LastQuery!.SourceType);
        Assert.Equal(platform.InvoiceId, Assert.Single(page.Items).InvoiceId);
    }
}
