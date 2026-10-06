using BizConnect.Notification.Application.Abstractions.Messaging;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Commands.TestConfiguration;

public sealed record TestConfigurationCommand : ICommand<ValidationView>;
