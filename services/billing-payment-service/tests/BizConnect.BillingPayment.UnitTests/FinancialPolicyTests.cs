using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Finance;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Payments;
using Microsoft.Extensions.Configuration;
using Xunit;
namespace BizConnect.BillingPayment.UnitTests;
public sealed class FinancialPolicyTests
{
    /* Named assertion step retained by RiskWorkflows.cs. */ public void ReceiptPayment_RequiresVerifiedCollectedPayment(){
        var invoice=new Invoice{TenantId=Guid.NewGuid(),SourceType=InvoiceSourceType.MEMBERSHIP_FEE};
        var payment=new PaymentTransaction{TransactionType=TransactionType.PAYMENT,Status=PaymentTransactionStatus.SUCCEEDED,
            PaymentIntentId=Guid.NewGuid(),VerifiedAt=DateTimeOffset.UtcNow,Amount=1000};
        FinancialRules.Payment(invoice,payment);
        foreach(var status in new[]{PaymentTransactionStatus.FAILED,PaymentTransactionStatus.PENDING,PaymentTransactionStatus.REVERSED}){
            payment.Status=status;Assert.Throws<BillingException>(()=>FinancialRules.Payment(invoice,payment));
        }
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task ExternalSecretResolver_IsExactReferenceFailClosedAndRedacted(){
        var empty=new ConfigurationPayOsSecretResolver(new ConfigurationBuilder().Build());
        Assert.Equal(422,(await Assert.ThrowsAsync<BillingException>(()=>empty.ResolveAsync("secret://missing",default))).Status);
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
            ["PayOSCredentials:test:Reference"]="secret://test",["PayOSCredentials:test:ClientId"]="fixture-client",
            ["PayOSCredentials:test:ApiKey"]="fixture-api",["PayOSCredentials:test:ChecksumKey"]="fixture-checksum"}).Build();
        var resolver=new ConfigurationPayOsSecretResolver(config);
        Assert.Equal("[REDACTED]",(await resolver.ResolveAsync("secret://test",default)).ToString());
        await Assert.ThrowsAsync<BillingException>(()=>resolver.ResolveAsync("secret://Test",default));
    }
}
