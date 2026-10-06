using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SaveTier;

public sealed class SaveTierCommandHandler(MembershipCatalogService catalog) : IRequestHandler<SaveTierCommand, MembershipTier>
{
    public Task<MembershipTier> Handle(SaveTierCommand request, CancellationToken cancellationToken)
        => catalog.WriteTierAsync(request.TenantId, request.TierId, request.Input, cancellationToken);
}
