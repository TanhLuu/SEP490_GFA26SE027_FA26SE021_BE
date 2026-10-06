using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Commands.RequestInformation;

public sealed record RequestInformationCommand(
    Guid RegistrationId,
    RequestRegistrationInformationRequest Request) : ICommand<AssociationRegistrationResponse>;
