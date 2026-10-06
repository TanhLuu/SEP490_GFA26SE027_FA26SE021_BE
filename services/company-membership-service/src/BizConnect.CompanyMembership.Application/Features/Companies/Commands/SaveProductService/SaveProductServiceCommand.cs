using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.SaveProductService;

public sealed record SaveProductServiceCommand(Guid CompanyId, Guid? ProductServiceId, ProductInput Input) : ICommand<ProductService>;
