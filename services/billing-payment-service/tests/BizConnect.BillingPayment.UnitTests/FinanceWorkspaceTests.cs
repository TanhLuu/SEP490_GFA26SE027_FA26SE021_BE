using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class FinanceWorkspaceTests
{
    private sealed class Store : IFinanceWorkspaceStore
    {
        public int Calls;
        public FinanceInvoiceFilter? Filter;
        public Task<FinanceInvoicePage> ListAsync(FinanceInvoiceFilter filter, CancellationToken ct)
        { Calls++; Filter = filter; return Task.FromResult(new FinanceInvoicePage([], 1, 20, 0, new(0,0,0,0,0,0), new([],1,20,0))); }
        public Task<FinanceInvoiceDetail?> DetailAsync(Guid id, int attemptPage, int transactionPage, int pageSize, CancellationToken ct)
        { Calls++; return Task.FromResult<FinanceInvoiceDetail?>(null); }
    }
    private static BillingActor Sa()
    {
        var actor = new BillingActor();
        actor.SetVerifiedIdentity(new(Guid.NewGuid(), "SUPER_ADMIN", "SYSTEM", "PLATFORM", null));
        return actor;
    }
    [Fact]
    public async Task AnonymousAndNonPlatformSaNeverReachTheReadStore()
    {
        var actor = new BillingActor(); var store = new Store(); var service = new FinanceWorkspaceService(actor, store);
        Assert.Equal(401, (await Assert.ThrowsAsync<BillingException>(() => service.ListAsync(new(), default))).Status);
        foreach (var (role, kind, scope) in new[] { ("ASSOCIATION_ADMIN","SYSTEM","TENANT"), ("BUSINESS_OWNER","SYSTEM","COMPANY"),
            ("CUSTOM_FINANCE","CUSTOM","TENANT"), ("SUPER_ADMIN","SYSTEM","TENANT") })
        {
            actor.SetVerifiedIdentity(new(Guid.NewGuid(),role,kind,scope,Guid.NewGuid()));
            Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.ListAsync(new(), default))).Status);
            Assert.Equal(403, (await Assert.ThrowsAsync<BillingException>(() => service.DetailAsync(Guid.NewGuid(),1,1,20,default))).Status);
        }
        Assert.Equal(0, store.Calls);
    }
    [Fact]
    public async Task UnboundedHistoryIsExplicitAndCalendarRangeIncludesTheEntireVietnameseDay()
    {
        var store = new Store(); var service = new FinanceWorkspaceService(Sa(),store);
        await service.ListAsync(new(),default);
        Assert.Null(store.Filter!.From); Assert.Null(store.Filter.To); Assert.Null(store.Filter.TenantId);
        await service.ListAsync(new() { FromDate=new(2026,10,24), ToDate=new(2026,10,24), DateField="PAID", Search="  bank-123  " },default);
        Assert.Equal(new DateTimeOffset(2026,10,23,17,0,0,TimeSpan.Zero),store.Filter!.From);
        Assert.Equal(new DateTimeOffset(2026,10,24,17,0,0,TimeSpan.Zero),store.Filter.To);
        Assert.Equal("bank-123",store.Filter.Search);
    }
    [Fact]
    public async Task InvalidFiltersAndPagesAreRejectedBeforeDatabaseReads()
    {
        var store = new Store(); var service = new FinanceWorkspaceService(Sa(),store);
        foreach (var query in new FinanceInvoiceQuery[] { new(){Page=0}, new(){PageSize=101},new(){UnlinkedPage=int.MaxValue},
            new(){TenantId=Guid.Empty},new(){SourceType=(InvoiceSourceType)99},new(){Status=(InvoiceStatus)99},
            new(){DateField="PROVIDER"},new(){Search="line\nbreak"},new(){Search=new string('x',101)},new(){FromDate=new(2026,1,1)},
            new(){FromDate=new(2026,2,1),ToDate=new(2026,1,1)},new(){FromDate=new(2024,1,1),ToDate=new(2026,1,1)},
            new(){FromDate=DateOnly.MinValue,ToDate=DateOnly.MinValue},new(){FromDate=DateOnly.MaxValue,ToDate=DateOnly.MaxValue} })
            Assert.Equal(400,(await Assert.ThrowsAsync<BillingException>(()=>service.ListAsync(query,default))).Status);
        Assert.Equal(400,(await Assert.ThrowsAsync<BillingException>(()=>service.DetailAsync(Guid.Empty,1,1,20,default))).Status);
        Assert.Equal(400,(await Assert.ThrowsAsync<BillingException>(()=>service.DetailAsync(Guid.NewGuid(),0,1,20,default))).Status);
        Assert.Equal(0,store.Calls);
        Assert.Equal(404,(await Assert.ThrowsAsync<BillingException>(()=>service.DetailAsync(Guid.NewGuid(),1,1,20,default))).Status);
    }
    [Fact]
    public void ReceivableAndCancellationAvailabilityNeverGrantSaTenantInvoiceCancellation()
    {
        var invoice = new Invoice { SourceType=InvoiceSourceType.PLATFORM_SUBSCRIPTION,PayeeType=PayeeType.PLATFORM,
            Status=InvoiceStatus.ISSUED,TotalAmount=100000,PaidAmount=0 };
        Assert.True(FinanceWorkspaceService.CanCancel(invoice)); Assert.Equal(100000,FinanceWorkspaceService.Remaining(invoice));
        invoice.SourceType=InvoiceSourceType.MEMBERSHIP_FEE;invoice.PayeeType=PayeeType.TENANT;invoice.PayeeId=Guid.NewGuid();
        Assert.False(FinanceWorkspaceService.CanCancel(invoice));
        invoice.Status=InvoiceStatus.VOID;Assert.Equal(0,FinanceWorkspaceService.Remaining(invoice));
        invoice.Status=InvoiceStatus.PAID;invoice.PaidAmount=100000;Assert.Equal(0,FinanceWorkspaceService.Remaining(invoice));
        Assert.False(FinanceWorkspaceService.CanCancel(invoice));
    }
}
