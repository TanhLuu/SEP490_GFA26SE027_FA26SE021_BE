using BizConnect.B2BNetworking.Application.Common;
using MediatR;

namespace BizConnect.B2BNetworking.Application.Features.Messaging.Queries.GetAttachmentFile;

public sealed class GetAttachmentFileQueryHandler(ICurrentActor actor, IMessagingStore repository,
    IPrivateMessageAttachmentStore store) : IRequestHandler<GetAttachmentFileQuery, AttachmentFile>
{
    public async Task<AttachmentFile> Handle(GetAttachmentFileQuery r, CancellationToken ct)
    {
        var account = MessagingAuthorization.Owner(actor, r.CompanyId);
        var file = await repository.GetAccessibleAttachmentAsync(r.CompanyId, account, r.AttachmentId, ct)
            ?? throw new RequestFailure(404, "ATTACHMENT_NOT_FOUND");
        var stream = await store.OpenAsync(new Domain.Entities.VerifiedAttachment(file.FileName, file.ObjectKey, file.ContentType,
            file.FileSizeBytes, file.ChecksumSha256), ct);
        return new(stream, file.FileName, file.ContentType);
    }
}
