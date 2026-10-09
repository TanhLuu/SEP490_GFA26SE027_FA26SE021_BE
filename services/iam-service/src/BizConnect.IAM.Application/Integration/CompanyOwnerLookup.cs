using BizConnect.IAM.Application.Common;
using MediatR;
namespace BizConnect.IAM.Application.Integration;
public sealed record CompanyOwnerLookupInput(Guid TenantId, IReadOnlyList<Guid> CompanyIds, string? EmailSearch = null);
public sealed record CompanyOwnerRecipient(Guid CompanyId, Guid AccountId, string Email, string DisplayName);
public interface ICompanyOwnerLookup
{ Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(CompanyOwnerLookupInput input, CancellationToken ct); }
public sealed record CompanyOwnerLookupQuery(CompanyOwnerLookupInput Input) : IRequest<IReadOnlyList<CompanyOwnerRecipient>>;
public sealed class CompanyOwnerLookupQueryHandler(ICompanyOwnerLookup lookup) : IRequestHandler<CompanyOwnerLookupQuery, IReadOnlyList<CompanyOwnerRecipient>>
{
    public Task<IReadOnlyList<CompanyOwnerRecipient>> Handle(CompanyOwnerLookupQuery query, CancellationToken ct)
    {
        var r = query.Input;
        if (r.TenantId == Guid.Empty || r.CompanyIds is null || r.CompanyIds.Count is < 1 or > 100 || r.CompanyIds.Any(x => x == Guid.Empty) ||
            r.CompanyIds.Distinct().Count() != r.CompanyIds.Count || r.EmailSearch is { } term && (term.Length is < 2 or > 255 || term.Any(char.IsControl)))
            throw new IamException("INVALID_OWNER_LOOKUP", ErrorKind.Validation);
        return lookup.LookupAsync(r, ct);
    }
}
