using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetAssociationCompanyNames;

public sealed class GetAssociationCompanyNamesQueryHandler(IBusinessActor actor, ICompanyDirectoryStore store)
    : IRequestHandler<GetAssociationCompanyNamesQuery, IReadOnlyList<CompanyName>>
{
    public async Task<IReadOnlyList<CompanyName>> Handle(GetAssociationCompanyNamesQuery request, CancellationToken ct)
    {
        await actor.CompanyNameReaderAsync(request.TenantId, ct);
        Rules.Require(request.CompanyIds is { Count: > 0 and <= 100 } && request.CompanyIds.All(id => id != Guid.Empty),
            400, "INVALID_COMPANY_IDS");
        var ids = request.CompanyIds!.Distinct().ToArray();
        var names = (await store.VerifiedCompanyNamesAsync(ids, ct)).ToDictionary(company => company.CompanyId);
        return ids.Where(names.ContainsKey).Select(id => names[id]).ToArray();
    }
}
