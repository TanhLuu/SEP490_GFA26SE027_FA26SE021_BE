using BizConnect.IAM.Application.Features.CompanyOwners;
using MediatR;

namespace BizConnect.IAM.Application.Features.B2B.Queries.GetB2BRepresentatives;

public sealed class GetB2BRepresentativesQueryHandler(ICompanyOwnerLookup owners, ICompanyRepresentationReader verifier)
    : IRequestHandler<GetB2BRepresentativesQuery, IReadOnlyList<CompanyRepresentative>>
{
    public async Task<IReadOnlyList<CompanyRepresentative>> Handle(GetB2BRepresentativesQuery request, CancellationToken ct)
    {
        var result = new List<CompanyRepresentative>();
        foreach (var owner in await owners.LookupCompanyAsync(request.CompanyId, ct))
            if (owner.Status == "ACTIVE" && (await verifier.ReadAsync(request.CompanyId, owner.AccountId, ct)).Represents)
                result.Add(new(request.CompanyId, owner.AccountId, owner.DisplayName));
        return result;
    }
}
