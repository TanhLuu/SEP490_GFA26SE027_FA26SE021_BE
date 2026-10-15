using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SetPackageActive;

public sealed class SetPackageActiveCommandHandler(MembershipCatalogService catalog) : IRequestHandler<SetPackageActiveCommand, MembershipPackage>
{
    public Task<MembershipPackage> Handle(SetPackageActiveCommand request, CancellationToken cancellationToken)
        => catalog.SetPackageActiveAsync(request.TenantId, request.PackageId, request.Active, cancellationToken);
}
