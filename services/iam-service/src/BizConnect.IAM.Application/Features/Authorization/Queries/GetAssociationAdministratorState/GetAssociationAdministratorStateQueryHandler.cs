using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetAssociationAdministratorState;

public sealed class GetAssociationAdministratorStateQueryHandler(IAccountLifecycleStore accounts, IRoleHolderReader holders, TimeProvider clock)
    : IRequestHandler<GetAssociationAdministratorStateQuery, AssociationAdministratorState>
{
    public async Task<AssociationAdministratorState> Handle(GetAssociationAdministratorStateQuery request, CancellationToken ct)
    {
        var account = await accounts.FindAccountAsync(request.AccountId, ct);
        var administrators = await holders.ActiveHoldersAsync("ASSOCIATION_ADMIN", ScopeType.TENANT, request.TenantId, clock.GetUtcNow(), 1000, ct);
        return new(request.TenantId, request.AccountId, account is not null,
            account is { Status: AccountStatus.ACTIVE, EmailVerifiedAt: not null }, administrators.Contains(request.AccountId));
    }
}
