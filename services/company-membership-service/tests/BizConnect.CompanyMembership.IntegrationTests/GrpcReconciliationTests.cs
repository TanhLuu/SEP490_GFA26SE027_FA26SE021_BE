using System.Security.Claims;
using BizConnect.CompanyMembership.API.Controllers;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using BizConnect.Contracts.Billing.V1;
using Grpc.Core;
using Microsoft.AspNetCore.Http;
using Xunit;
namespace Reconciliation;
public sealed class GrpcReconciliationTests
{
    private sealed class Credentials : IBillingCallCredentials { public Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose,Guid tenant,CancellationToken ct)=>Task.FromResult(new BillingCallCredential("Bearer","controlled-test")); }
    [Theory] [InlineData("ISSUED")] [InlineData("PAID")] [InlineData("UNKNOWN")]
    public async Task Invoice_status_and_source_validation_survive_rpc_mapping(string status)
    {
        var tenant=Guid.NewGuid();var company=Guid.NewGuid();var obligation=Guid.NewGuid();var due=DateTimeOffset.UtcNow.AddDays(1);
        using var wire=new Wire(_=>Task.FromResult(Wire.Rpc(new MembershipFeeInvoiceResponse {InvoiceId=Guid.NewGuid().ToString("D"),TenantId=tenant.ToString("D"),SourceType="MEMBERSHIP_FEE",SourceId=obligation.ToString("D"),PayerType="COMPANY",PayerId=company.ToString("D"),PayeeType="TENANT",PayeeId=tenant.ToString("D"),DueAt=due.ToString("O"),Status=status})));
        using var client=new BillingMembershipFeeClient(new HttpClient(wire),new Credentials(),"https://localhost:5600/");
        var request=new MembershipFeeInvoiceRequestV1(obligation,tenant,company,Guid.NewGuid(),due);
        if(status=="UNKNOWN")await Assert.ThrowsAsync<BusinessException>(()=>client.CreateAsync(request,default));
        else {var result=await client.CreateAsync(request,default);Assert.Equal(status,result.Status);Assert.Equal(obligation,result.SourceId);Assert.Equal(company,result.PayerId);}
        Assert.Single(wire.Paths);
    }
    [Theory] [InlineData(StatusCode.Unauthenticated)] [InlineData(StatusCode.PermissionDenied)] [InlineData(StatusCode.InvalidArgument)] [InlineData(StatusCode.FailedPrecondition)]
    public async Task Billing_invoice_rejection_is_terminal(StatusCode rejection)
    {
        using var wire=new Wire(_=>Task.FromResult(Wire.Rpc(code:rejection)));
        using var client=new BillingMembershipFeeClient(new HttpClient(wire),new Credentials(),"https://localhost:5600/");
        var error=await Assert.ThrowsAsync<BusinessException>(()=>client.CreateAsync(new MembershipFeeInvoiceRequestV1(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),DateTimeOffset.UtcNow.AddDays(1)),default));
        Assert.Equal(rejection == StatusCode.InvalidArgument ? 400 : rejection == StatusCode.FailedPrecondition ? 409 : 503,error.Status);Assert.Single(wire.Paths);
    }
    [Fact]
    public async Task Billing_invoice_rejection_preserves_422_without_rest_downgrade()
    {
        using var wire=new Wire(_=> {var response=Wire.Rpc(code:StatusCode.InvalidArgument); response.TrailingHeaders.Add("http-status","422");return Task.FromResult(response);});
        using var client=new BillingMembershipFeeClient(new HttpClient(wire),new Credentials(),"https://localhost:5600/");
        var error=await Assert.ThrowsAsync<BusinessException>(()=>client.CreateAsync(new MembershipFeeInvoiceRequestV1(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),DateTimeOffset.UtcNow.AddDays(1)),default));
        Assert.Equal(422,error.Status);Assert.Equal("BILLING_RULE_UNAVAILABLE",error.Code);Assert.Single(wire.Paths);
    }
    [Theory] [InlineData("PLATFORM")] [InlineData("OTHER_TENANT")]
    public async Task Engagement_requires_exact_tenant_before_query(string scope)
    {
        var http=new DefaultHttpContext();http.User=new ClaimsPrincipal(new ClaimsIdentity([new Claim("insights.read.tenant",scope=="PLATFORM"?scope:Guid.NewGuid().ToString("D"))]));
        var called=false;var service=new InsightsReadController(Sender.Create(_=>{called=true;throw new Exception("Must not query");})){ControllerContext=new Microsoft.AspNetCore.Mvc.ControllerContext{HttpContext=http}};
        var result=await service.EngagementSignals(Guid.NewGuid(),Guid.NewGuid(),DateTimeOffset.UtcNow.AddDays(-30),DateTimeOffset.UtcNow,default);
        Assert.IsType<Microsoft.AspNetCore.Mvc.ForbidResult>(result);Assert.False(called);
    }
}
