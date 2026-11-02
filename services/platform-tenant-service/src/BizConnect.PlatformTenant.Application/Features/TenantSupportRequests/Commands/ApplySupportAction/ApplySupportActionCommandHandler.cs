using BizConnect.Storage;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.ApplySupportAction;
public sealed class ApplySupportActionCommandHandler(ISupportWriteStore writes, ISupportMessageStore messages, ISupportAttachmentStore files) : IRequestHandler<ApplySupportActionCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(ApplySupportActionCommand r, CancellationToken ct)
    {
        return await writes.InTransactionAsync(async () =>
        {
            var request = await writes.LockAsync(r.TenantId, r.RequestId, ct) ?? throw new NotFoundException("Support request was not found.");
            var ids = (r.Input.AttachmentIds ?? []).Order().ToArray();
            var body = r.Input.Body.Trim();
            var hash = SupportRules.InputHash(r.Role, r.Action, body, ids);
            var existing = await messages.ExistingAsync(r.RequestId, r.Actor, r.Input.ClientRequestId, ct);
            if (existing is not null)
            {
                if (existing.InputHash != hash)
                    throw new ConflictException("This reply key belongs to different content.");
                return SupportRules.View(request);
            }

            if (request.Version != r.Input.Version)
                throw new ConflictException("Support request changed. Reload before replying.");
            var attachments = await files.PendingAsync(r.RequestId, r.Actor, ids, ct);
            if (attachments.Length != ids.Length)
                throw new ApplicationValidationException("Attachments must belong to this request and account.");
            try
            {
                var receiver = r.Role == "SA" && request.RecipientTenantId is null || r.Role == "AA" && request.RecipientTenantId is not null;
                switch (r.Action)
                {
                    case "REPLY":
                        request.Reply(receiver);
                        break;
                    case "RESOLVE" when receiver:
                        request.Resolve(r.Now, body);
                        break;
                    case "REOPEN" when !receiver && r.Role is "AA" or "BUSINESS":
                        request.Reopen();
                        break;
                    default:
                        throw new ApplicationValidationException("Unsupported support action.");
                }

                request.AdvanceVersion();
                var activity = SupportRules.Activity(request, r.Actor, r.Role, r.Action, body, r.Now, r.Input.ClientRequestId, hash);
                writes.Add(activity.Message);
                writes.Add(activity.Notice);
                foreach (var attachment in attachments)
                    attachment.MessageId = activity.Message.MessageId;
                await writes.SaveAsync(ct);
                return SupportRules.View(request);
            }
            catch (DomainValidationException ex)
            {
                throw new ConflictException(ex.Message, ex);
            }
        }, ct);
    }
}
