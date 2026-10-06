using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.DeleteVisibilityPolicy;

public sealed class DeleteVisibilityPolicyCommandHandler(CompanyProfileService profiles) : IRequestHandler<DeleteVisibilityPolicyCommand, bool>
{
    public Task<bool> Handle(DeleteVisibilityPolicyCommand request, CancellationToken cancellationToken)
        => profiles.DeleteVisibilityAsync(request.CompanyId, request.ResourceType, request.Input, cancellationToken);
}
