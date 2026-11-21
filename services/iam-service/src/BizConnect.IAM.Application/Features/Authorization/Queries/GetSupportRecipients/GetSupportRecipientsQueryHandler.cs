using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Queries.GetSupportRecipients;

public sealed class GetSupportRecipientsQueryHandler(IRoleHolderReader holders, TimeProvider clock) : IRequestHandler<GetSupportRecipientsQuery, Guid[]>
{
    private const int Limit = 1000;

    public async Task<Guid[]> Handle(GetSupportRecipientsQuery request, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (request.Side == "SA")
            return await holders.ActiveHoldersAsync("SUPER_ADMIN", ScopeType.PLATFORM, null, now, Limit, ct);
        var admins = await holders.ActiveHoldersAsync("ASSOCIATION_ADMIN", ScopeType.TENANT, request.TenantId, now, Limit, ct);
        // Staff who may read the association's support requests also handle them.
        var staff = request.TenantId is { } tenant ? await holders.PermissionHoldersAsync("TENANT_SUPPORT_READ", tenant, now, Limit, ct) : [];
        return admins.Concat(staff).Distinct().Take(Limit).ToArray();
    }
}
