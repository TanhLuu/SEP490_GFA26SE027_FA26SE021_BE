using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.AssignCompanyIndustry;

public sealed class AssignCompanyIndustryCommandHandler(CompanyProfileService profiles) : IRequestHandler<AssignCompanyIndustryCommand, CompanyIndustry>
{
    public Task<CompanyIndustry> Handle(AssignCompanyIndustryCommand request, CancellationToken cancellationToken)
        => profiles.IndustryAsync(request.CompanyId, request.IndustryId, request.Input, cancellationToken);
}
