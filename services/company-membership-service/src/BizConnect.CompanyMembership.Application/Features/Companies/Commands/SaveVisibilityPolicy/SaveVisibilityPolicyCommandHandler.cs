using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveVisibilityPolicy;

public sealed class SaveVisibilityPolicyCommandHandler(CompanyProfileService profiles) : IRequestHandler<SaveVisibilityPolicyCommand, CompanyVisibilityPolicy>
{
    public Task<CompanyVisibilityPolicy> Handle(SaveVisibilityPolicyCommand request, CancellationToken cancellationToken)
        => profiles.VisibilityAsync(request.CompanyId, request.ResourceType, request.Input, cancellationToken);
}
