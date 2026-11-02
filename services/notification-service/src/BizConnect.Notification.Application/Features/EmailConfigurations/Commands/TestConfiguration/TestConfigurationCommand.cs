using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.TestConfiguration;

public sealed record TestConfigurationCommand : ICommand<ValidationView>;
