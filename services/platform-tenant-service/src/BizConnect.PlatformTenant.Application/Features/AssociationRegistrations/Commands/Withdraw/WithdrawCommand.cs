using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AssociationRegistrations.Commands.Withdraw;

public sealed record WithdrawCommand(
    Guid RegistrationId,
    WithdrawAssociationRegistrationRequest Request) : ICommand<AssociationRegistrationResponse>;
