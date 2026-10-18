using System.Reflection;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class PayerInvoiceHistoryTests
{
    [Fact]
    public async Task CompanyHistoryForcesVerifiedPayerAndDoesNotRequireCurrentMembership()
    {
        var company = Guid.NewGuid(); var actor = Owner(company);
        var store = DispatchProxy.Create<IInvoiceStore, Store>(); var spy = (Store)(object)store;
        var service = new InvoiceService(store, actor, new(), TimeProvider.System);
        await service.ListAsync(new() { Page = 2, PageSize = 10 }, default);
        Assert.Equal(PayerType.COMPANY, spy.Filter!.PayerType); Assert.Equal(company, spy.Filter.PayerId);
        Assert.Null(spy.Tenant); Assert.Null(spy.Filter.Status); Assert.Null(spy.Filter.SourceType);
        Assert.Equal(2, spy.Filter.Page); Assert.Equal(10, spy.Filter.PageSize);
        var tenant = Guid.NewGuid();
        await service.ListAsync(new() { TenantId = tenant, Status = InvoiceStatus.VOID, SourceType = InvoiceSourceType.EVENT_FEE }, default);
        Assert.Equal(tenant, spy.Tenant); Assert.Equal(company, spy.Filter.PayerId);
        Assert.Equal(InvoiceStatus.VOID, spy.Filter.Status); Assert.Equal(InvoiceSourceType.EVENT_FEE, spy.Filter.SourceType);
    }
    [Fact]
    public async Task CompanyCannotRequestAnotherPayerOrTenantPayer()
    {
        var store = DispatchProxy.Create<IInvoiceStore, Store>();
        var service = new InvoiceService(store, Owner(Guid.NewGuid()), new(), TimeProvider.System);
        foreach (var query in new[] { new InvoiceQuery { PayerId = Guid.NewGuid() }, new InvoiceQuery { PayerType = PayerType.TENANT } })
            Assert.Equal("INVOICE_READ_FORBIDDEN", (await Assert.ThrowsAsync<BillingException>(() => service.ListAsync(query, default))).Code);
        Assert.Null(((Store)(object)store).Filter);
    }
    [Theory]
    [InlineData("CUSTOM", "COMPANY", false)]
    [InlineData("SYSTEM", "TENANT", false)]
    [InlineData("SYSTEM", "COMPANY", true)]
    public async Task InvalidBusinessIdentityDoesNotReachStore(string kind, string scope, bool empty)
    {
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", kind, scope, empty ? Guid.Empty : Guid.NewGuid()));
        var store = DispatchProxy.Create<IInvoiceStore, Store>();
        await Assert.ThrowsAsync<BillingException>(() => new InvoiceService(store, actor, new(), TimeProvider.System).ListAsync(new(), default));
        Assert.Null(((Store)(object)store).Filter);
    }
    private static BillingActor Owner(Guid company)
    {
        var actor = new BillingActor(); actor.SetVerifiedIdentity(new(Guid.NewGuid(), "BUSINESS_OWNER", "SYSTEM", "COMPANY", company)); return actor;
    }
    public class Store : DispatchProxy
    {
        public InvoiceQuery? Filter; public Guid? Tenant;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IInvoiceStore.ListAsync), method!.Name);
            Filter = (InvoiceQuery)args![0]!; Tenant = (Guid?)args[1];
            return Task.FromResult(new Page<Invoice>([], Filter.Page, Filter.PageSize, 0));
        }
    }
}
