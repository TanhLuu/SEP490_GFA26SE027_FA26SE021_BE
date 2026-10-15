using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;

public sealed class ListVerifiedCompaniesQueryHandler(CompanyProfileService profiles) : IRequestHandler<ListVerifiedCompaniesQuery, AdminCompanyPage>
{
    public Task<AdminCompanyPage> Handle(ListVerifiedCompaniesQuery request, CancellationToken cancellationToken)
        => profiles.AdminListAsync(request.Status, request.Search, request.PageNumber, request.PageSize, cancellationToken);
}
