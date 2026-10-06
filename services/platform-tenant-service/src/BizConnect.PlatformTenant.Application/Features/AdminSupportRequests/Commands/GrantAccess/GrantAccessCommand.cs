using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.GrantAccess;

public sealed record GrantAccessCommand(
    Guid RequestId,
    CreateSupportAccessGrantRequest Request) : ICommand<SupportAccessGrantResponse>;
