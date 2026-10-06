using BizConnect.Notification.Application.Abstractions.Messaging;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailConfiguration;

public sealed record GetEmailConfigurationQuery : IQuery<ConfigurationState>;
