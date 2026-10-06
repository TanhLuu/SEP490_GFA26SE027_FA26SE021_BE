using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetTierActive;

public sealed class SetTierActiveCommandHandler(MembershipCatalogService catalog) : IRequestHandler<SetTierActiveCommand, MembershipTier>
{
    public Task<MembershipTier> Handle(SetTierActiveCommand request, CancellationToken cancellationToken)
        => catalog.SetTierActiveAsync(request.TenantId, request.TierId, request.Active, cancellationToken);
}
