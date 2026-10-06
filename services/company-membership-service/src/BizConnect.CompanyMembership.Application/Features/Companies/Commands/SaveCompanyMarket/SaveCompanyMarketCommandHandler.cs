using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveCompanyMarket;

public sealed class SaveCompanyMarketCommandHandler(CompanyProfileService profiles) : IRequestHandler<SaveCompanyMarketCommand, CompanyMarket>
{
    public Task<CompanyMarket> Handle(SaveCompanyMarketCommand request, CancellationToken cancellationToken)
        => profiles.MarketAsync(request.CompanyId, request.MarketId, request.Input, cancellationToken);
}
