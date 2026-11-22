using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings;

namespace BizConnect.B2BNetworking.Infrastructure.External;

internal static class RepresentativeDisplayNames
{
    // Display enrichment only; commands continue to use the uncached live representation verifier.
    internal static async Task<Dictionary<(Guid Account, Guid Company), string>> ReadAsync(
        ICompanyRepresentativeDirectory? directory, IEnumerable<Guid> companies, CancellationToken ct)
    {
        var names = new Dictionary<(Guid, Guid), string>();
        if (directory is null) return names;
        foreach (var batch in companies.Distinct().Chunk(4))
        {
            var rows = await Task.WhenAll(batch.Select(async company =>
            {
                try { return (Company: company, People: await directory.GetAsync(company, ct)); }
                catch (RequestFailure error) when (error.Status == 503)
                {
                    return (Company: company, People: (IReadOnlyList<CompanyRepresentative>)Array.Empty<CompanyRepresentative>());
                }
            }));
            foreach (var row in rows)
                foreach (var person in row.People) names[(person.AccountId, row.Company)] = person.DisplayName;
        }
        return names;
    }
}
