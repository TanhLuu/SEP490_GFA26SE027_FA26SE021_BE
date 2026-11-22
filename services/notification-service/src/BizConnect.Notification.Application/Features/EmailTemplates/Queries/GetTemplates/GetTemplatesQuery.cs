using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplates;

public sealed record GetTemplatesQuery : IQuery<TemplateView[]>;
