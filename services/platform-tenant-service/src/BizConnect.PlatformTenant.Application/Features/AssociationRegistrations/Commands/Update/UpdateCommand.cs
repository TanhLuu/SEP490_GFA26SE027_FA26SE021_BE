using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.Update;

public sealed record UpdateCommand(
    Guid RegistrationId,
    UpdateAssociationRegistrationRequest Request) : ICommand<AssociationRegistrationResponse>;
