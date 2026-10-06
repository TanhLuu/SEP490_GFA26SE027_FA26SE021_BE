using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.Submit;

public sealed record SubmitCommand(
    Guid RegistrationId) : ICommand<AssociationRegistrationResponse>;
