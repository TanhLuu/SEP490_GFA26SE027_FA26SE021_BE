using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.RemoveTierBenefit;

public sealed class RemoveTierBenefitCommandHandler(MembershipCatalogService catalog) : IRequestHandler<RemoveTierBenefitCommand, bool>
{
    public Task<bool> Handle(RemoveTierBenefitCommand request, CancellationToken cancellationToken)
        => catalog.RemoveBenefitAsync(request.TenantId, request.TierId, request.BenefitId, cancellationToken);
}
