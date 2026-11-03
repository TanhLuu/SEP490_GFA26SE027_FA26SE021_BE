using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetPaymentActivity;
public sealed class GetPaymentActivityQueryHandler(ICompanyDataStore store) : IRequestHandler<GetPaymentActivityQuery, CompanyPaymentActivity?>
{
    public async Task<CompanyPaymentActivity?> Handle(GetPaymentActivityQuery request, CancellationToken ct)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == request.CompanyId, ct);
        return company is null ? null : new(company.CompanyId, company.Status.ToString(), company.Version);
    }
}
