using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Commands.Approve;

public sealed record ApproveCommand(
    Guid RegistrationId) : ICommand<AssociationRegistrationApprovalResponse>;
