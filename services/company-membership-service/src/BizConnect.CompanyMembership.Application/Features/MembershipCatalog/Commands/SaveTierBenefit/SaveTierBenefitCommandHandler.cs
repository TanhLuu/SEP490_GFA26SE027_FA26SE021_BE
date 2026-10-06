using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SaveTierBenefit;

public sealed class SaveTierBenefitCommandHandler(MembershipCatalogService catalog) : IRequestHandler<SaveTierBenefitCommand, MembershipTierBenefit>
{
    public Task<MembershipTierBenefit> Handle(SaveTierBenefitCommand request, CancellationToken cancellationToken)
        => catalog.WriteBenefitAsync(request.TenantId, request.TierId, request.BenefitId, request.Input, cancellationToken);
}
