using MediatR;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplates;

public sealed class GetTemplatesQueryHandler(IEmailTemplateStore store) : IRequestHandler<GetTemplatesQuery, TemplateView[]>
{
    public async Task<TemplateView[]> Handle(GetTemplatesQuery query, CancellationToken ct)
    {
        var result = new List<TemplateView>();
        foreach (var template in await store.ListAsync(ct))
            result.Add(TemplateView.From(template, await store.VersionsAsync(template.NotificationTemplateId, ct)));
        return result.ToArray();
    }
}
