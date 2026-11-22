using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.RefreshInitialPayment;
public sealed record RefreshInitialPaymentCommand(Guid RegistrationId, Guid IntentId) : ICommand<JsonElement>;
