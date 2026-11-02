using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplate;

public sealed record GetTemplateQuery(Guid TemplateId) : IQuery<TemplateView>;
