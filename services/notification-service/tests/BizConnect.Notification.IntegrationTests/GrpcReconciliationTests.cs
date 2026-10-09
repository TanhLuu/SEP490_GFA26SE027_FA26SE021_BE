using BizConnect.Notification.API.GrpcServices;
using BizConnect.Notification.Application.EmailDelivery;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Contracts.Notification.V1;
using Grpc.Core;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Xunit;
namespace Reconciliation;
public sealed class GrpcReconciliationTests
{
    [Theory] [InlineData(DeliveryStatus.SENT,true)] [InlineData(DeliveryStatus.FAILED,false)] [InlineData(DeliveryStatus.PENDING,false)]
    public async Task Delivery_status_never_claims_acceptance_without_sent(DeliveryStatus status,bool accepted)
    {
        var id=Guid.NewGuid();var correlation=Guid.NewGuid().ToString("D");var call=new Call();call.Headers.Add("x-correlation-id",correlation);
        var mediator=Sender.Create(_=>new EmailDeliveryResult(id,Guid.NewGuid(),status,"SAFE_RESULT"));
        var service=new GrpcNotificationEmailService(mediator,NullLogger<GrpcNotificationEmailService>.Instance);
        var request=new DeliverEmailRequest {RequestId=id.ToString("D"),TemplateCode="MEMBERSHIP_INVITATION",Locale="vi-VN",RecipientEmail="controlled@example.test",CorrelationId=correlation};
        var result=await service.DeliverMembershipInvitationEmail(request,call);Assert.Equal(accepted,result.Accepted);Assert.Equal(status.ToString(),result.Status);Assert.Equal(id.ToString("D"),result.RequestId);
        await Assert.ThrowsAsync<RpcException>(()=>service.DeliverEmail(request,call));
        request.TemplateCode="EMAIL_VERIFICATION";await Assert.ThrowsAsync<RpcException>(()=>service.DeliverMembershipInvitationEmail(request,call));
    }
    [Fact] public void Company_and_iam_have_separate_policies()
    {
        var type=typeof(GrpcNotificationEmailService);
        var iam=type.GetMethod(nameof(GrpcNotificationEmailService.DeliverEmail))!.GetCustomAttributes(typeof(AuthorizeAttribute),false).Cast<AuthorizeAttribute>().Single().Policy;
        var company=type.GetMethod(nameof(GrpcNotificationEmailService.DeliverMembershipInvitationEmail))!.GetCustomAttributes(typeof(AuthorizeAttribute),false).Cast<AuthorizeAttribute>().Single().Policy;
        Assert.NotNull(iam);Assert.NotNull(company);Assert.NotEqual(iam,company);
    }
}
