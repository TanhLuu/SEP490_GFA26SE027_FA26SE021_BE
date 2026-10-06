using BizConnect.Notification.Application.Abstractions.Messaging;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SaveConfiguration;

public sealed record SaveConfigurationCommand(SaveEmailConfiguration Request, Guid ActorId) : ICommand<EmailConfigurationView>;
