using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.ListVerifiedCompanies;
public sealed class ListVerifiedCompaniesQueryHandler(IBusinessActor actor, ICompanyDirectoryStore directoryStore) : IRequestHandler<ListVerifiedCompaniesQuery, AdminCompanyPage>
{
    public async Task<AdminCompanyPage> Handle(ListVerifiedCompaniesQuery request, CancellationToken cancellationToken)
    {
        var status = request.Status;
        var search = request.Search;
        var page = request.PageNumber;
        var pageSize = request.PageSize;
        var ct = cancellationToken;
        await actor.SuperAdminAsync(ct);
        Rules.Page(page, pageSize);
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        Rules.Require(status is null || (Enum.IsDefined(status.Value) && status != CompanyStatus.PENDING_VERIFICATION), 400, "INVALID_STATUS");
        return await directoryStore.VerifiedCompaniesAsync(status, search, page, pageSize, ct);
    }
}
