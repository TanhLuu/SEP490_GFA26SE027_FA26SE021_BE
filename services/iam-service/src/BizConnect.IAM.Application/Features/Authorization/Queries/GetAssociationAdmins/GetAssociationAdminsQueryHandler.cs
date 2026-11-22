using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetAssociationAdmins;

public sealed class GetAssociationAdminsQueryHandler(IRoleHolderReader holders, TimeProvider clock) : IRequestHandler<GetAssociationAdminsQuery, Guid[]>
{
    public Task<Guid[]> Handle(GetAssociationAdminsQuery request, CancellationToken ct) =>
        holders.ActiveHoldersAsync("ASSOCIATION_ADMIN", ScopeType.TENANT, request.TenantId, clock.GetUtcNow(), 1000, ct);
}
