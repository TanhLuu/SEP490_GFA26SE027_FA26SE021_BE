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
    /* Named assertion step retained by RiskWorkflows.cs. */ public void RefundValidation_AuthorityAmountsAndCollectedPaymentAreRequired(){
        var tenant=Guid.NewGuid();var invoice=new Invoice{TenantId=tenant,SourceType=InvoiceSourceType.MEMBERSHIP_FEE,Currency="VND"};
        var aa=new BillingIdentity(Guid.NewGuid(),"ASSOCIATION_ADMIN","SYSTEM","TENANT",tenant);
        FinancialRules.Admin(aa,invoice);
        foreach(var user in new[]{aa with{ScopeId=Guid.NewGuid()},aa with{RoleKind="CUSTOM"},aa with{RoleCode="BUSINESS_OWNER"},
            new BillingIdentity(Guid.NewGuid(),"SUPER_ADMIN","SYSTEM","PLATFORM",null)})
            Assert.Equal(403,Assert.Throws<BillingException>(()=>FinancialRules.Admin(user,invoice)).Status);
        invoice.SourceType=InvoiceSourceType.PLATFORM_SUBSCRIPTION;
        FinancialRules.Admin(new(Guid.NewGuid(),"SUPER_ADMIN","SYSTEM","PLATFORM",null),invoice);
        Assert.Throws<BillingException>(()=>FinancialRules.Admin(aa,invoice));
        var request=new RefundRequest(Guid.NewGuid(),1000,"Valid reason");
        FinancialRules.Request(request);
        foreach(var amount in new[]{0m,-1m,999m,1000.1m,50000001m})Assert.Throws<BillingException>(()=>FinancialRules.Request(request with{Amount=amount}));
        Assert.Throws<BillingException>(()=>FinancialRules.Request(request with{Reason="bad\r\nreason"}));
        var payment=new PaymentTransaction{TransactionType=TransactionType.PAYMENT,Status=PaymentTransactionStatus.SUCCEEDED,
            PaymentIntentId=Guid.NewGuid(),VerifiedAt=DateTimeOffset.UtcNow,Amount=1000,Currency="VND"};
        FinancialRules.Payment(invoice,payment);
        foreach(var status in new[]{PaymentTransactionStatus.FAILED,PaymentTransactionStatus.PENDING,PaymentTransactionStatus.REVERSED}){
            payment.Status=status;Assert.Throws<BillingException>(()=>FinancialRules.Payment(invoice,payment));
        }
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public void ReconciliationMatching_RequiresIdentityAmountAndBothSides(){
        var local=new PaymentTransaction{Amount=500000,ProviderTransactionId="123"};
        Assert.Equal(MatchStatus.MATCHED,FinancialRules.Match(true,123,500000,local));
        Assert.Equal(MatchStatus.AMOUNT_MISMATCH,FinancialRules.Match(true,123,499999,local));
        Assert.Equal(MatchStatus.MISSING_SYSTEM,FinancialRules.Match(true,123,500000,null));
        Assert.Equal(MatchStatus.MISSING_PROVIDER,FinancialRules.Match(false,0,500000,local));
        Assert.Equal(MatchStatus.MISSING_PROVIDER,FinancialRules.Match(true,124,500000,local));
        Assert.True(FinancialRules.RefundFailure(1080));Assert.True(FinancialRules.RefundFailure(1081));Assert.True(FinancialRules.RefundFailure(1088));
        Assert.False(FinancialRules.RefundFailure(40));Assert.False(FinancialRules.RefundFailure(7000));Assert.False(FinancialRules.RefundFailure(9000));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public void RefundCanonicalization_UsesOfficialOrderInvariantUtf8AndStableIdentities(){
        var order=new MoMoRefundOrder("request","BR-order",123,150000,"Hoàn tiền & kiểm tra");
        Assert.Equal("accessKey=access&amount=150000&description=Hoàn tiền & kiểm tra&orderId=BR-order&partnerCode=partner&requestId=request&transId=123",
            MoMoProtocol.RefundInput("access","partner",order));
        var signature=MoMoProtocol.Sign(MoMoProtocol.RefundInput("access","partner",order),"fake");
        Assert.True(MoMoProtocol.Matches(signature,MoMoProtocol.RefundInput("access","partner",order),"fake"));
        Assert.False(MoMoProtocol.Matches(signature,MoMoProtocol.RefundInput("access","partner",order with{Amount=150001}),"fake"));
        Assert.False(MoMoProtocol.Matches(signature,MoMoProtocol.RefundInput("access","partner",order),"wrong"));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task ExternalSecretResolver_IsExactReferenceFailClosedAndRedacted(){
        var empty=new ConfigurationMoMoSecretResolver(new ConfigurationBuilder().Build());
        Assert.Equal(422,(await Assert.ThrowsAsync<BillingException>(()=>empty.ResolveAsync("secret://missing",default))).Status);
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
            ["MoMoCredentials:test:Reference"]="secret://test",["MoMoCredentials:test:AccessKey"]="fixture-access",["MoMoCredentials:test:SecretKey"]="fixture-secret"}).Build();
        var resolver=new ConfigurationMoMoSecretResolver(config);
        Assert.Equal("[REDACTED]",(await resolver.ResolveAsync("secret://test",default)).ToString());
        await Assert.ThrowsAsync<BillingException>(()=>resolver.ResolveAsync("secret://Test",default));
    }
}
