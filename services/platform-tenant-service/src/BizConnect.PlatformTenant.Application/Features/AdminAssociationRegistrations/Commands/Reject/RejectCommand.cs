using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Commands.Reject;

public sealed record RejectCommand(
    Guid RegistrationId,
    RejectAssociationRegistrationRequest Request) : ICommand<AssociationRegistrationResponse>;
