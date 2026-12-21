using BizConnect.CompanyMembership.Application.Features.Companies;

namespace BizConnect.CompanyMembership.UnitTests.Common;

public sealed class FakeCompanyOwners : ICompanyOwnerLookup
{
    public List<(Guid Tenant, IReadOnlyList<Guid> Companies)> OwnerCalls { get; } = [];
    public Dictionary<Guid, CompanyOwnerRecipient> Owners { get; } = [];

    public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(Guid tenant, IReadOnlyList<Guid> companies, CancellationToken ct)
    {
        OwnerCalls.Add((tenant, companies));
        return Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>(companies.Where(Owners.ContainsKey).Select(c => Owners[c]).ToArray());
    }
}
