using BizConnect.Notification.Application.Administration;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplate;

public sealed class GetTemplateQueryHandler(INotificationAdministration administration) : IRequestHandler<GetTemplateQuery, TemplateView>
{
    public Task<TemplateView> Handle(GetTemplateQuery request, CancellationToken cancellationToken)
        => administration.GetTemplate(request.TemplateId, cancellationToken);
}
