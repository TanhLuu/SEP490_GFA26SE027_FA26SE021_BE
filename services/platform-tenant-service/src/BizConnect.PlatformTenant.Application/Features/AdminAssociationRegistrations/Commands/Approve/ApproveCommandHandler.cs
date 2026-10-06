using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminAssociationRegistrations.Commands.Approve;

public sealed class ApproveCommandHandler(ITenantOnboardingService service)
    : IRequestHandler<ApproveCommand, AssociationRegistrationApprovalResponse>
{
    public Task<AssociationRegistrationApprovalResponse> Handle(ApproveCommand request, CancellationToken cancellationToken) =>
        service.ApproveRegistrationAsync(request.RegistrationId, cancellationToken);
}
