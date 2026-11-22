using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Commands.CreateTemplateVersion;

public sealed record CreateTemplateVersionCommand(Guid TemplateId, NewTemplateVersion Request) : ICommand<TemplateVersionView>;
