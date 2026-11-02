using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Cancel;
public sealed record CancelCommand(Guid RegistrationId, Guid SubscriptionId) : ICommand<bool>;
