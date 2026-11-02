using BizConnect.Notification.Application.Common;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplate;

public sealed class GetTemplateQueryHandler(IEmailTemplateStore store) : IRequestHandler<GetTemplateQuery, TemplateView>
{
    public async Task<TemplateView> Handle(GetTemplateQuery query, CancellationToken ct)
    {
        var template = await store.FindAsync(query.TemplateId, ct) ?? throw new AdminFault(404, "EMAIL_TEMPLATE_NOT_FOUND");
        return TemplateView.From(template, await store.VersionsAsync(query.TemplateId, ct));
    }
}
