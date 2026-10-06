using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry;

public sealed record UnassignCompanyIndustryCommand(Guid CompanyId, Guid IndustryId, VersionCommand Input) : ICommand<bool>;
