using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;

public sealed class SavePackageCommandHandler(MembershipCatalogService catalog) : IRequestHandler<SavePackageCommand, MembershipPackage>
{
    public Task<MembershipPackage> Handle(SavePackageCommand request, CancellationToken cancellationToken)
        => catalog.WritePackageAsync(request.TenantId, request.PackageId, request.Input, cancellationToken);
}
