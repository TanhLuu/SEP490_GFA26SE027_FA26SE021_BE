using MediatR;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Application.Features.Notices.Commands.RecordNoticeRead;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotice;
using BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotices;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
/// <summary>A member reads the notices addressed to them; only recipients see a notice.</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}/my-notices")]
public sealed class MyNoticesController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<PageResult<MemberNoticeView>> List(Guid tenantId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        sender.Send(new GetMyNoticesQuery(tenantId, page, pageSize), ct);

    [HttpGet("{noticeId:guid}")]
    public Task<MemberNoticeView> Get(Guid tenantId, Guid noticeId, CancellationToken ct) => sender.Send(new GetMyNoticeQuery(tenantId, noticeId), ct);

    [HttpPost("{noticeId:guid}/read")]
    public async Task<IActionResult> Read(Guid tenantId, Guid noticeId, CancellationToken ct)
    {
        await sender.Send(new RecordNoticeReadCommand(tenantId, noticeId), ct);
        return NoContent();
    }
}
