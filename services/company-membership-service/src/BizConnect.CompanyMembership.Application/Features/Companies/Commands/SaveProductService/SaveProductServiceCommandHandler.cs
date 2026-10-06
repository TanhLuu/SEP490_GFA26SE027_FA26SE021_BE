using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveProductService;

public sealed class SaveProductServiceCommandHandler(CompanyProfileService profiles) : IRequestHandler<SaveProductServiceCommand, ProductService>
{
    public Task<ProductService> Handle(SaveProductServiceCommand request, CancellationToken cancellationToken)
        => profiles.ProductAsync(request.CompanyId, request.ProductServiceId, request.Input, cancellationToken);
}
