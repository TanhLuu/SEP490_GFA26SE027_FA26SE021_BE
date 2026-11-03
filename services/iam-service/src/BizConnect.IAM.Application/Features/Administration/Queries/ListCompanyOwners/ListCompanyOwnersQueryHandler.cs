using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.CompanyOwners;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Queries.ListCompanyOwners;

public sealed class ListCompanyOwnersQueryHandler(ICompanyOwnerLookup lookup, IScopedAuthorizationService authorization,
    ICurrentAccount current) : IRequestHandler<ListCompanyOwnersQuery, IReadOnlyList<CompanyOwnerContact>>
{
    public async Task<IReadOnlyList<CompanyOwnerContact>> Handle(ListCompanyOwnersQuery request, CancellationToken ct)
    {
        if (!current.IsAuthenticated) throw new IamException("UNAUTHORIZED", ErrorKind.Unauthorized);
        var decision = await authorization.AuthorizeAsync(current.AccountId, current.SessionId,
            "iam.accounts.read", new(ScopeType.PLATFORM, null), ct);
        if (!decision.Allowed)
            throw new IamException(decision.Reason == "MFA_REQUIRED" ? "MFA_REQUIRED" : "FORBIDDEN", ErrorKind.Forbidden);
        if (request.CompanyId == Guid.Empty) throw new IamException("INVALID_COMPANY_ID", ErrorKind.Validation);
        var owners = await lookup.LookupCompanyAsync(request.CompanyId, ct);
        return owners.Select(x => new CompanyOwnerContact(x.AccountId, x.DisplayName, x.Email, x.Phone, x.Status, x.StatusReason)).ToArray();
    }
}
