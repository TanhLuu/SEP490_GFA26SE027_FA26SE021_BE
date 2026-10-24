using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Xunit;

namespace BizConnect.BillingPayment.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class EngagementPaymentTests(PostgreSqlFixture fixture)
{
    [Fact] public async Task OverdueFactsCountOnlyUnpaidCompanyInvoicesPayableToTheSelectedAssociation()
    {
        await using var database=await fixture.CreateDatabaseAsync();await using var db=database.OpenContext();
        var tenant=Guid.NewGuid();var company=Guid.NewGuid();var now=DateTimeOffset.UtcNow;
        Invoice Invoice(InvoiceStatus status=InvoiceStatus.ISSUED,Guid? owner=null,Guid? payer=null,int dueDays=-2,InvoiceSourceType source=InvoiceSourceType.MEMBERSHIP_FEE)
        {
            var t=owner??tenant;
            return new(){InvoiceId=Guid.NewGuid(),TenantId=t,PayerType=PayerType.COMPANY,PayerId=payer??company,
                PayeeType=PayeeType.TENANT,PayeeId=t,SourceType=source,SourceId=Guid.NewGuid(),InvoiceNumber="TEST-"+Guid.NewGuid().ToString("N"),
                Subtotal=10000,TotalAmount=10000,PaidAmount=status==InvoiceStatus.PAID?10000:0,Status=status,
                IssuedAt=now.AddDays(-5),DueAt=now.AddDays(dueDays),PaidAt=status==InvoiceStatus.PAID?now.AddDays(-1):null,
                CreatedAt=now.AddDays(-5),UpdatedAt=now,Version=1};
        }
        var platform=Invoice();platform.PayerType=PayerType.TENANT;platform.PayerId=tenant;
        platform.PayeeType=PayeeType.PLATFORM;platform.PayeeId=null;platform.SourceType=InvoiceSourceType.PLATFORM_SUBSCRIPTION;
        db.Invoices.AddRange(Invoice(),Invoice(source:InvoiceSourceType.EVENT_FEE),Invoice(InvoiceStatus.PAID),
            Invoice(InvoiceStatus.VOID),Invoice(dueDays:2),Invoice(owner:Guid.NewGuid()),Invoice(payer:Guid.NewGuid()),platform);
        await db.SaveChangesAsync();
        var reader=new EngagementPaymentReader(db);var facts=await reader.ReadAsync(tenant,company,default);
        Assert.Equal(2,facts.OverdueInvoices);Assert.NotNull(facts.OldestDueAt);Assert.Equal(tenant,facts.TenantId);Assert.Equal(company,facts.CompanyId);
        var empty=await reader.ReadAsync(tenant,Guid.NewGuid(),default);Assert.Equal(0,empty.OverdueInvoices);Assert.Null(empty.OldestDueAt);
    }
}
