using MediatR;
namespace BizConnect.IAM.Application.Features.B2B;
public sealed record CompanyRepresentation(Guid CompanyId, Guid AccountId, bool Represents);
public interface ICompanyRepresentationReader { Task<CompanyRepresentation> ReadAsync(Guid company, Guid account, CancellationToken ct); }
public sealed record GetCompanyRepresentationQuery(Guid CompanyId, Guid AccountId) : IRequest<CompanyRepresentation>;
public sealed class CompanyRepresentationHandler(ICompanyRepresentationReader reader) : IRequestHandler<GetCompanyRepresentationQuery, CompanyRepresentation>
{
    public Task<CompanyRepresentation> Handle(GetCompanyRepresentationQuery r, CancellationToken ct) => reader.ReadAsync(r.CompanyId, r.AccountId, ct);
}
public sealed record CompanyRepresentative(Guid CompanyId, Guid AccountId, string DisplayName);
public sealed record GetB2BRepresentativesQuery(Guid CompanyId) : IRequest<IReadOnlyList<CompanyRepresentative>>;
public sealed class B2BRepresentativesHandler(Integration.ICompanyOwnerLookup owners, ICompanyRepresentationReader verifier)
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
