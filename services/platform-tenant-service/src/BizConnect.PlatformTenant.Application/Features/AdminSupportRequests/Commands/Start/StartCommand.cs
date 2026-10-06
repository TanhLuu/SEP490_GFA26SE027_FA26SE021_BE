using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.Start;

public sealed record StartCommand(
    Guid RequestId) : ICommand<SupportRequestResponse>;
