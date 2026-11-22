using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Meetings;

namespace BizConnect.B2BNetworking.Infrastructure.External;

public sealed class CompanyRepresentativeDirectory(PrivateAuthorityClient client) : ICompanyRepresentativeDirectory
{
    public async Task<IReadOnlyList<CompanyRepresentative>> GetAsync(Guid company, CancellationToken ct)
    {
        var rows = await client.GetAsync<CompanyRepresentative[]>("iam-service", $"api/internal/b2b/companies/{company:D}/representatives", "company_id", company, ct);
        if (rows.Length > 100 || rows.Any(x => x.CompanyId != company || x.AccountId == Guid.Empty || string.IsNullOrWhiteSpace(x.DisplayName)) ||
            rows.Select(x => x.AccountId).Distinct().Count() != rows.Length)
            throw new RequestFailure(503, "IAM_INVALID_REPRESENTATION");
        return rows;
    }
}
