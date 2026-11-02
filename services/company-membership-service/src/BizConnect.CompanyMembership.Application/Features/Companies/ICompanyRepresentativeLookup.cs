using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies;
public interface ICompanyRepresentativeLookup
{
    Task<string?> NameAsync(Guid companyId, CancellationToken ct);
}
