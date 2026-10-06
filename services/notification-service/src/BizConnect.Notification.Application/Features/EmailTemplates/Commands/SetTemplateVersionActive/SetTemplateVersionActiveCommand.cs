using BizConnect.Notification.Application.Abstractions.Messaging;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Features.EmailTemplates.Commands.SetTemplateVersionActive;

public sealed record SetTemplateVersionActiveCommand(Guid TemplateId, Guid VersionId, ActivateTemplateVersion Request) : ICommand<TemplateVersionView>;
