using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.CancelInitialPayment;
public sealed record CancelInitialPaymentCommand(Guid RegistrationId, Guid SubscriptionId) : ICommand<bool>;
