using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.ArchiveProductService;

public sealed record ArchiveProductServiceCommand(Guid CompanyId, Guid ProductServiceId, VersionCommand Input) : ICommand<ProductService>;
