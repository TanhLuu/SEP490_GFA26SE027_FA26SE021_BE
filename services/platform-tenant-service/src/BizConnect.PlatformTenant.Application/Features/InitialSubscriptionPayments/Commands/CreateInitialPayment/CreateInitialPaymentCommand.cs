using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.CreateInitialPayment;
public sealed record CreateInitialPaymentCommand(Guid RegistrationId, Guid ClientRequestId, string? ReturnOrigin = null, string? ReturnPath = null) : ICommand<JsonElement>;
