using BizConnect.Notification.Application.Abstractions.Messaging;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.Features.EmailConfigurations.Queries.GetEmailProviders;

public sealed record GetEmailProvidersQuery : IQuery<ProviderView[]>;
