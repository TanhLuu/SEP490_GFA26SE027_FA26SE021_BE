using MediatR;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.RemindNotice;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.SendNotice;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotice;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNoticeRecipients;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotices;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
/// <summary>Association managers send notices to an audience, follow who has read them and remind the others.</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}/notices")]
public sealed class NoticesController(ISender sender) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(NoticeView), StatusCodes.Status201Created)]
    public async Task<ActionResult<NoticeView>> Send(Guid tenantId, NoticeWriteRequest request, CancellationToken ct)
    {
        var result = await sender.Send(new SendNoticeCommand(tenantId, request), ct);
        return CreatedAtAction(nameof(Get), new { tenantId, noticeId = result.NoticeId }, result);
    }

    [HttpGet]
    public Task<PageResult<NoticeView>> List(Guid tenantId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new GetNoticesQuery(tenantId, page, pageSize), ct);

    [HttpGet("{noticeId:guid}")]
    public Task<NoticeView> Get(Guid tenantId, Guid noticeId, CancellationToken ct) => sender.Send(new GetNoticeQuery(tenantId, noticeId), ct);

    [HttpGet("{noticeId:guid}/recipients")]
    public Task<PageResult<NoticeRecipientView>> Recipients(Guid tenantId, Guid noticeId, CancellationToken ct, [FromQuery] bool unreadOnly = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new GetNoticeRecipientsQuery(tenantId, noticeId, unreadOnly, page, pageSize), ct);

    [HttpPost("{noticeId:guid}/reminders")]
    public Task<NoticeView> Remind(Guid tenantId, Guid noticeId, NoticeReminderRequest request, CancellationToken ct) =>
        sender.Send(new RemindNoticeCommand(tenantId, noticeId, request.Version), ct);
}
