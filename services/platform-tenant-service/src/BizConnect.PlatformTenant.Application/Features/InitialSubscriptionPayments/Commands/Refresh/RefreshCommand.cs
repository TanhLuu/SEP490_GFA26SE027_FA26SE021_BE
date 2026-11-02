using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using MediatR;
using System.Text.Json;

namespace BizConnect.PlatformTenant.Application.Features.InitialSubscriptionPayments.Commands.Refresh;
public sealed record RefreshCommand(Guid RegistrationId, Guid IntentId) : ICommand<JsonElement>;
