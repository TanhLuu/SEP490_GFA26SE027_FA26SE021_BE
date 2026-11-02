using BizConnect.Notification.Application.Abstractions.Messaging;

namespace BizConnect.Notification.Application.Features.MobilePush.Queries.GetPushConfiguration;

/// <summary>Whether the server has Firebase push turned on.</summary>
public sealed record GetPushConfigurationQuery : IQuery<bool>;
