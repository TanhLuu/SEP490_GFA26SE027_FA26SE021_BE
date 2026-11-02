using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public abstract class MembershipDisplayReaderContext(ICompanyDataStore store, MediatR.ISender mediator, TimeProvider? clock = null)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly MediatR.ISender mediator = mediator;
    protected readonly TimeProvider? clock = clock;
    protected async Task<(Dictionary<Guid, string> Companies, Dictionary<Guid, string> Packages)> NamesAsync(Guid[] companies, Guid[] packages, CancellationToken ct)
    {
        // Bounded to the authorized result page; no directory enumeration or per-row query.
        var companyRows = companies.Length == 0 ? [] : await store.ListAsync<Company>(x => companies.Contains(x.CompanyId), ct);
        var packageRows = packages.Length == 0 ? [] : await store.ListAsync<MembershipPackage>(x => packages.Contains(x.PackageId), ct);
        return (companyRows.ToDictionary(x => x.CompanyId, x => string.IsNullOrWhiteSpace(x.DisplayName) ? x.LegalName : x.DisplayName), packageRows.ToDictionary(x => x.PackageId, x => x.Name));
    }
}
