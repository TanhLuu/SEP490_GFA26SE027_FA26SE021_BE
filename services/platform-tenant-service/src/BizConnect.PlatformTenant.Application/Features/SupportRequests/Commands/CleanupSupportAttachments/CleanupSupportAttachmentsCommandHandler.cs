using BizConnect.Storage;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CleanupSupportAttachments;
public sealed class CleanupSupportAttachmentsCommandHandler(ISupportWriteStore writes, ISupportAttachmentStore files, IPrivateFileStorage storage) : IRequestHandler<CleanupSupportAttachmentsCommand, int>
{
    public async Task<int> Handle(CleanupSupportAttachmentsCommand r, CancellationToken ct)
    {
        var expired = await writes.InTransactionAsync(async () =>
        {
            var rows = await files.LockExpiredAsync(r.Now.AddDays(-1), ct);
            writes.Remove(rows);
            await writes.SaveAsync(ct);
            return rows;
        }, ct);
        foreach (var file in expired)
            await storage.DeleteAsync("support", file.SupportRequestId, file.ObjectKey, ct);
        return expired.Length;
    }
}
