using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiContext;
namespace BizConnect.CompanyMembership.Application.Features.AiContext.Commands.SyncAiContext;
public sealed class SyncAiContextCommandHandler(IAiMembershipSnapshotSource source, IAiMembershipProjectionClient client) : IRequestHandler<SyncAiContextCommand, AiContextSyncResult>
{
    public async Task<AiContextSyncResult> Handle(SyncAiContextCommand request, CancellationToken cancellationToken)
    {
        var tenant = request.TenantId;
        var page = request.PageNumber;
        var size = request.PageSize;
        var maxPages = request.MaxPages;
        var ct = cancellationToken;
        Rules.Require(tenant != Guid.Empty && maxPages is >= 1 and <= 100 && page + maxPages <= 100001, 400, "AI_SYNC_INVALID_INPUT");
        Rules.Page(page, size);
        var sent = 0;
        for (var offset = 0; offset < maxPages; offset++)
        {
            var rows = await source.PageAsync(tenant, page + offset, size, AiMembershipSnapshotRules.Eligible, AiMembershipSnapshotRules.Project, ct);
            foreach (var row in rows)
            {
                await client.SendAsync(row, ct);
                sent++;
            }

            if (rows.Count < size)
                return new(sent, null);
        }

        return new(sent, page + maxPages);
    }
}
