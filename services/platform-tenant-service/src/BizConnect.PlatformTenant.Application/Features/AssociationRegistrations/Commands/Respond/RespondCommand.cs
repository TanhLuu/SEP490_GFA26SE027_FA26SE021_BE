using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.Respond;

public sealed record RespondCommand(
    Guid RegistrationId,
    Guid InformationRequestId,
    RespondRegistrationInformationRequest Request) : ICommand<AssociationRegistrationResponse>;
