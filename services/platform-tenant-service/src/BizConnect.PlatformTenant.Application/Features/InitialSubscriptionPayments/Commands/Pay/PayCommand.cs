using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using MediatR;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Pay;

public sealed record PayCommand(
    Guid RegistrationId,
    Guid ClientRequestId) : ICommand<JsonElement>;
