using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.DeleteCompanyMarket;

public sealed record DeleteCompanyMarketCommand(Guid CompanyId, Guid MarketId, VersionCommand Input) : ICommand<bool>;
