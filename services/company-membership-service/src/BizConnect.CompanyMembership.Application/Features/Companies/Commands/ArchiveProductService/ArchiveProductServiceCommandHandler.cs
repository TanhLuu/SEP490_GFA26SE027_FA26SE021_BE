using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ArchiveProductService;

public sealed class ArchiveProductServiceCommandHandler(CompanyProfileService profiles) : IRequestHandler<ArchiveProductServiceCommand, ProductService>
{
    public Task<ProductService> Handle(ArchiveProductServiceCommand request, CancellationToken cancellationToken)
        => profiles.ArchiveProductAsync(request.CompanyId, request.ProductServiceId, request.Input, cancellationToken);
}
