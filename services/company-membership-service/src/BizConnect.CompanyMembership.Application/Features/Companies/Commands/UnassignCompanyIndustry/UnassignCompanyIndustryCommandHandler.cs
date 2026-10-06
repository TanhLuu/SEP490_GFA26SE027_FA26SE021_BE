using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Commands.UnassignCompanyIndustry;

public sealed class UnassignCompanyIndustryCommandHandler(CompanyProfileService profiles) : IRequestHandler<UnassignCompanyIndustryCommand, bool>
{
    public Task<bool> Handle(UnassignCompanyIndustryCommand request, CancellationToken cancellationToken)
        => profiles.UnassignIndustryAsync(request.CompanyId, request.IndustryId, request.Input, cancellationToken);
}
