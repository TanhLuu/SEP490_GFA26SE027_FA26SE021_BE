using BizConnect.Notification.Application.Abstractions.Messaging;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Queries.GetTemplates;

public sealed record GetTemplatesQuery : IQuery<TemplateView[]>;
