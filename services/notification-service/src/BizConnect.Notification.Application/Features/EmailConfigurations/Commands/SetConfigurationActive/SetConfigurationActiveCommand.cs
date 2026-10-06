using BizConnect.Notification.Application.Abstractions.Messaging;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.SetConfigurationActive;

public sealed record SetConfigurationActiveCommand(ConfigurationVersion Request, Guid ActorId, bool Active) : ICommand<EmailConfigurationView>;
