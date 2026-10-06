using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.DeleteCompanyMarket;

public sealed class DeleteCompanyMarketCommandHandler(CompanyProfileService profiles) : IRequestHandler<DeleteCompanyMarketCommand, bool>
{
    public Task<bool> Handle(DeleteCompanyMarketCommand request, CancellationToken cancellationToken)
        => profiles.DeleteMarketAsync(request.CompanyId, request.MarketId, request.Input, cancellationToken);
}
