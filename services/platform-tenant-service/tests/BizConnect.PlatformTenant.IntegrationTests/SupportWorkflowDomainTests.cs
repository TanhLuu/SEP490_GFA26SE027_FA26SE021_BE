using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class SupportWorkflowDomainTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static SupportRequest Ticket() => SupportRequest.Create(Guid.NewGuid(), Guid.NewGuid(), "Question", "Details", Now);
    [Fact] public void First_receiver_reply_starts_work_but_requester_reply_does_not()
    {
        var request=Ticket(); request.Reply(false); Assert.Equal(SupportRequestStatus.OPEN,request.Status);
        request.Reply(true); Assert.Equal(SupportRequestStatus.IN_PROGRESS,request.Status);
        request.Reply(false); Assert.Equal(SupportRequestStatus.IN_PROGRESS,request.Status);
    }
    [Fact] public void Resolution_requires_work_and_a_result()
    {
        var request=Ticket(); Assert.Throws<DomainValidationException>(()=>request.Resolve(Now,"Result"));
        request.Reply(true); Assert.Throws<DomainValidationException>(()=>request.Resolve(Now," "));
        request.Resolve(Now,"Result"); Assert.Equal(SupportRequestStatus.RESOLVED,request.Status);
        Assert.Equal("Result",request.ResolutionText);
        Assert.Throws<DomainValidationException>(()=>request.Reply(false));
        Assert.Throws<DomainValidationException>(()=>request.Resolve(Now,"Overwrite"));
    }
    [Fact] public void Reopening_has_no_confirmation_deadline_and_clears_only_the_current_result()
    {
        var request=Ticket(); request.Reply(true); request.Resolve(Now.AddYears(-1),"Old result"); request.Reopen();
        Assert.Equal(SupportRequestStatus.IN_PROGRESS,request.Status); Assert.Null(request.ResolvedAt); Assert.Null(request.ResolutionText);
        request.Resolve(Now,"New result"); Assert.Equal("New result",request.ResolutionText);
    }
    [Fact] public void Only_resolved_requests_can_reopen()
    {
        var request=Ticket(); Assert.Throws<DomainValidationException>(request.Reopen);
        request.Reply(true); Assert.Throws<DomainValidationException>(request.Reopen);
    }
}
