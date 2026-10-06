using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveCompanyMarket;

public sealed record SaveCompanyMarketCommand(Guid CompanyId, Guid? MarketId, MarketInput Input) : ICommand<CompanyMarket>;
