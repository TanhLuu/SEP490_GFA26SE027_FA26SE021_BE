namespace BizConnect.CompanyMembership.Application.Business;

public interface ICompanyRepresentativeLookup
{
    Task<string?> NameAsync(Guid companyId, CancellationToken ct);
}
