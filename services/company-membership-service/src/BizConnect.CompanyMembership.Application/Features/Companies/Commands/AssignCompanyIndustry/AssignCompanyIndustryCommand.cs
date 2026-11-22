using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;
public sealed record AssignCompanyIndustryCommand(Guid CompanyId, Guid IndustryId, VersionCommand Input) : ICommand<CompanyIndustryView>;
