using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

// Pure state-machine tests: no factory, database, container or network.
public sealed class SupportWorkflowDomainTests
{
    private static readonly DateTimeOffset Now = new(2026,10,15,0,0,0,TimeSpan.Zero);
    private static SupportRequest Ticket() => SupportRequest.Create(Guid.NewGuid(),Guid.NewGuid(),"PLATFORM_TECHNICAL","Không mở được chức năng","Các bước tái hiện",Now);
    private static SupportRequest Resolved() { var request=Ticket();request.Start();request.Resolve(Now,"Đã khắc phục cấu hình và kiểm tra lại.");return request; }
    [Fact] public void Resolution_requires_acceptance_and_result()
    {
        var request=Ticket();
        Assert.Throws<DomainValidationException>(()=>request.Resolve(Now,"Kết quả"));
        request.Start();
        Assert.Throws<DomainValidationException>(()=>request.Resolve(Now," "));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS,request.Status);
    }
    [Fact] public void Question_and_answer_return_to_processing()
    {
        var request=Ticket(); request.Start();request.WaitForReply();
        Assert.Equal(SupportRequestStatus.WAITING_FOR_AA,request.Status);
        request.Reply(true);Assert.Equal(SupportRequestStatus.WAITING_FOR_AA,request.Status);
        request.Reply(false);Assert.Equal(SupportRequestStatus.IN_PROGRESS,request.Status);
    }
    [Fact] public void Reminder_occurs_once_on_day_five_without_extending_deadline()
    {
        var request=Resolved();
        Assert.Equal(Now.AddDays(7),request.AutoCloseAt);
        Assert.False(request.Remind(Now.AddDays(5).AddTicks(-1)));
        Assert.True(request.Remind(Now.AddDays(5)));
        Assert.False(request.Remind(Now.AddDays(6)));
        Assert.Equal(Now.AddDays(7),request.AutoCloseAt);
    }
    [Fact] public void Auto_close_is_not_an_AA_confirmation()
    {
        var request=Resolved();
        Assert.Throws<DomainValidationException>(()=>request.Close(Now.AddDays(7).AddTicks(-1),null,true));
        request.Close(Now.AddDays(7),null,true);
        Assert.Equal(SupportRequestStatus.CLOSED,request.Status);
        Assert.Equal("NO_RESPONSE",request.ClosureReason);Assert.Null(request.ClosedByAccountId);
    }
    [Fact] public void Confirmation_is_attributed_to_AA()
    {
        var request=Resolved();var actor=Guid.NewGuid();request.Close(Now.AddDays(1),actor);
        Assert.Equal("AA_CONFIRMED",request.ClosureReason);Assert.Equal(actor,request.ClosedByAccountId);
    }
    [Fact] public void Reporting_remaining_issue_cancels_reminder_and_deadline()
    {
        var request=Resolved();request.Remind(Now.AddDays(5));request.Reopen(Now.AddDays(6));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS,request.Status);
        Assert.Null(request.AutoCloseAt);Assert.Null(request.ResolvedAt);Assert.Null(request.ReminderSentAt);Assert.Null(request.ResolutionText);
        Assert.False(request.Remind(Now.AddDays(8)));
        request.Resolve(Now.AddDays(8),"Kết quả mới");Assert.Equal(Now.AddDays(15),request.AutoCloseAt);
    }
    [Fact] public void At_deadline_reopen_and_confirmation_are_no_longer_allowed()
    {
        var request=Resolved();
        Assert.Throws<DomainValidationException>(()=>request.Reopen(Now.AddDays(7)));
        Assert.Throws<DomainValidationException>(()=>request.Close(Now.AddDays(7),Guid.NewGuid()));
        Assert.False(request.Remind(Now.AddDays(7)));
    }
    [Fact] public void Resolved_and_closed_tickets_reject_ordinary_replies()
    {
        var request=Resolved();Assert.Throws<DomainValidationException>(()=>request.Reply(false));
        request.Close(Now.AddDays(1),Guid.NewGuid());Assert.Throws<DomainValidationException>(()=>request.Reply(true));
    }
    [Fact] public void Resolution_cannot_be_replaced_without_reopening()
    {
        var request=Resolved();Assert.Throws<DomainValidationException>(()=>request.Resolve(Now.AddDays(1),"Khác"));
        Assert.Equal(Now.AddDays(7),request.AutoCloseAt);
    }
    [Fact] public void AA_can_only_cancel_before_work_started()
    {
        var request=Ticket();request.Cancel();Assert.Equal(SupportRequestStatus.CANCELLED,request.Status);
        Assert.Throws<DomainValidationException>(()=>request.Reply(false));
        var started=Ticket();started.Start();Assert.Throws<DomainValidationException>(()=>started.Cancel());
    }
}
