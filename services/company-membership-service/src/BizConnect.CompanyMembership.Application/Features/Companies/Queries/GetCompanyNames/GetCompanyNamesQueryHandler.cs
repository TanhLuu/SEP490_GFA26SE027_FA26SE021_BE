using BizConnect.CompanyMembership.Application.Common;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;

public sealed class GetCompanyNamesQueryHandler(IBusinessActor actor, ICompanyDirectoryStore store)
    : IRequestHandler<GetCompanyNamesQuery, IReadOnlyList<CompanyName>>
{
    public async Task<IReadOnlyList<CompanyName>> Handle(GetCompanyNamesQuery request, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        Rules.Require(request.CompanyIds is { Count: > 0 and <= 100 } && request.CompanyIds.All(id => id != Guid.Empty),
            400, "INVALID_COMPANY_IDS");
        var ids = request.CompanyIds!.Distinct().ToArray();
        var names = (await store.VerifiedCompanyNamesAsync(ids, ct)).ToDictionary(company => company.CompanyId);
        return ids.Where(names.ContainsKey).Select(id => names[id]).ToArray();
    }
}
