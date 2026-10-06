using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.RevokeAccess;

public sealed record RevokeAccessCommand(
    Guid RequestId,
    Guid GrantId) : ICommand<SupportAccessGrantResponse>;
