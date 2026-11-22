using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNoticeRecipients;
public sealed class GetNoticeRecipientsQueryHandler(INoticeStore notices, INoticeRecipientStore recipients, IParticipantDirectory names,
    ICommunityAccessAuthorizer access) : IRequestHandler<GetNoticeRecipientsQuery, PageResult<NoticeRecipientView>>
{
    public async Task<PageResult<NoticeRecipientView>> Handle(GetNoticeRecipientsQuery query, CancellationToken ct)
    {
        access.EnsureTenantPermission(query.TenantId, CommunityPermissions.CONTENT_MANAGE);
        _ = await notices.FindAsync(query.TenantId, query.NoticeId, ct) ?? throw new NotFoundException();
        var page = await recipients.RecipientsAsync(query.TenantId, query.NoticeId, query.UnreadOnly, new PageRequest(query.Page, query.PageSize), ct);
        IReadOnlyDictionary<Guid, string> companies;
        try
        {
            var found = await names.ReadAsync(query.TenantId, [], page.Items.Select(x => x.CompanyId).Distinct().ToArray(), ct);
            companies = found.GroupBy(x => x.CompanyId).ToDictionary(x => x.Key, x => x.First().CompanyName);
        }
        catch (ExternalDependencyUnavailableException)
        {
            // Names are a convenience; the read state stays available without them.
            companies = new Dictionary<Guid, string>();
        }
        return new(page.Items.Select(x => new NoticeRecipientView(x.CompanyId, companies.GetValueOrDefault(x.CompanyId), x.AccountId,
            x.DeliveredAt, x.ReadAt)).ToArray(), page.TotalCount, page.Page, page.PageSize);
    }
}
