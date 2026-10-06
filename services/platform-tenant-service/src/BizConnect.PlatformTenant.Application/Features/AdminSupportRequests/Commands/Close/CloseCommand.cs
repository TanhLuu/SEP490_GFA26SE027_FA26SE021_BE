using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Commands.Close;

public sealed record CloseCommand(
    Guid RequestId) : ICommand<SupportRequestResponse>;
