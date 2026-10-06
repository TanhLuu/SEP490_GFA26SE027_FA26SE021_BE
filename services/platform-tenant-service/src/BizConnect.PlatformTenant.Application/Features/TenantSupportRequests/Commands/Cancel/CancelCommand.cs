using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.Cancel;

public sealed record CancelCommand(
    Guid TenantId,
    Guid RequestId) : ICommand<SupportRequestResponse>;
