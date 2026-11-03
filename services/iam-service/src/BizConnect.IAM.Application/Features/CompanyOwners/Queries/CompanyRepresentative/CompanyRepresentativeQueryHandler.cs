using BizConnect.IAM.Application.Common;
using MediatR;

namespace BizConnect.IAM.Application.Features.CompanyOwners.Queries.CompanyRepresentative;

public sealed class CompanyRepresentativeQueryHandler(ICompanyOwnerLookup owners) : IRequestHandler<CompanyRepresentativeQuery, CompanyRepresentativeName>
{
    public async Task<CompanyRepresentativeName> Handle(CompanyRepresentativeQuery request, CancellationToken ct)
    {
        if (request.CompanyId == Guid.Empty) throw new IamException("INVALID_COMPANY_ID");
        var current = await owners.LookupCompanyAsync(request.CompanyId, ct);
        // Never infer a single representative from ambiguous ownership; disclose only the name.
        return new(current.Count == 1 ? current[0].DisplayName : null);
    }
}
