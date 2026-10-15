using BizConnect.BillingPayment.API.GrpcServices;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.Contracts.Billing.V1;
using Xunit;
namespace Reconciliation;
public sealed class GrpcReconciliationTests
{
    [Theory] [InlineData(InvoiceStatus.ISSUED)] [InlineData(InvoiceStatus.PAID)]
    public async Task Invoice_response_retains_authoritative_status_and_decimal_snapshot(InvoiceStatus status)
    {
        Assert.Null(MembershipFeeInvoiceResponse.Descriptor.FindFieldByName("currency"));
        Assert.Null(SubscriptionInvoiceResponse.Descriptor.FindFieldByName("currency"));
        Assert.Null(CreateSubscriptionInvoiceRequest.Descriptor.FindFieldByName("currency"));
        var tenant=Guid.NewGuid();var company=Guid.NewGuid();var obligation=Guid.NewGuid();var due=DateTimeOffset.UtcNow.AddDays(1);
        var invoice=new InvoiceResultV1(Guid.NewGuid(),"TEST",tenant,InvoiceSourceType.MEMBERSHIP_FEE,obligation,PayerType.COMPANY,company,PayeeType.TENANT,tenant,12.75m,12.75m,0,status,DateTimeOffset.UtcNow,due,1);
        var service=new GrpcMembershipFeeService(Sender.Create(_=>new MembershipFeeInvoiceOutcome(true,invoice)));
        var result=await service.CreateMembershipFeeInvoice(new CreateMembershipFeeInvoiceRequest {TenantId=tenant.ToString("D"),CompanyId=company.ToString("D"),ObligationId=obligation.ToString("D"),PackageId=Guid.NewGuid().ToString("D"),DueAt=due.ToString("O")},new Call());
        Assert.Equal(status.ToString(),result.Status);Assert.Equal("12.75",result.TotalAmount);Assert.Equal(tenant.ToString("D"),result.TenantId);Assert.Equal(obligation.ToString("D"),result.SourceId);Assert.Equal(company.ToString("D"),result.PayerId);
    }
}
