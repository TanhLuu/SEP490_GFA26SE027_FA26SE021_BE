using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.Resolve;

public sealed record ResolveCommand(
    Guid RequestId) : ICommand<SupportRequestResponse>;
