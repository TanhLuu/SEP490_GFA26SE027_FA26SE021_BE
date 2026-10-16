using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;

public sealed record AssignCompanyIndustryCommand(Guid CompanyId, Guid IndustryId, VersionCommand Input) : ICommand<CompanyIndustry>;
