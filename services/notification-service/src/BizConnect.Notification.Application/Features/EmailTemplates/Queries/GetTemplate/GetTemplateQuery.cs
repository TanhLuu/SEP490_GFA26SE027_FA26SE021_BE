using BizConnect.Notification.Application.Abstractions.Messaging;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplate;

public sealed record GetTemplateQuery(Guid TemplateId) : IQuery<TemplateView>;
