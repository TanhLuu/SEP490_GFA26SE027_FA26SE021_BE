using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;
public sealed record AssignCompanyIndustryCommand(Guid CompanyId, Guid IndustryId, VersionCommand Input) : ICommand<CompanyIndustry>;
