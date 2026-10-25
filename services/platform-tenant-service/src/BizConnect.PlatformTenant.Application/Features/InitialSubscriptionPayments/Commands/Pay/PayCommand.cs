using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Pay;

public sealed record PayCommand(
    Guid RegistrationId,
    Guid ClientRequestId, string? ReturnOrigin = null, string? ReturnPath = null) : ICommand<JsonElement>;
