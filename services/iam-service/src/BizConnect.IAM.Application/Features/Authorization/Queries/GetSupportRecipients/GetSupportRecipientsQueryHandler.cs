using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetSupportRecipients;

public sealed class GetSupportRecipientsQueryHandler(IRoleHolderReader holders, TimeProvider clock) : IRequestHandler<GetSupportRecipientsQuery, Guid[]>
{
    public Task<Guid[]> Handle(GetSupportRecipientsQuery request, CancellationToken ct) => request.Side == "SA"
        ? holders.ActiveHoldersAsync("SUPER_ADMIN", ScopeType.PLATFORM, null, clock.GetUtcNow(), 1000, ct)
        : holders.ActiveHoldersAsync("ASSOCIATION_ADMIN", ScopeType.TENANT, request.TenantId, clock.GetUtcNow(), 1000, ct);
}
