using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailConfiguration;

public sealed record GetEmailConfigurationQuery : IQuery<ConfigurationState>;
