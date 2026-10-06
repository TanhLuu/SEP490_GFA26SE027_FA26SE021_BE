using BizConnect.Notification.Application.Administration;
using MediatR;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplates;

public sealed class GetTemplatesQueryHandler(INotificationAdministration administration) : IRequestHandler<GetTemplatesQuery, TemplateView[]>
{
    public Task<TemplateView[]> Handle(GetTemplatesQuery request, CancellationToken cancellationToken)
        => administration.GetTemplates(cancellationToken);
}
