using BizConnect.Storage;
using BizConnect.PlatformTenant.Domain.Exceptions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Commands.CreateSupportTicket;
public sealed class CreateSupportTicketCommandHandler(ISupportRequestStore reads, ISupportWriteStore writes, IPrivateFileStorage storage) : IRequestHandler<CreateSupportTicketCommand, SupportRequestResponse>
{
    public async Task<SupportRequestResponse> Handle(CreateSupportTicketCommand r, CancellationToken ct)
    {
        var request = r.Request;
        var now = r.Now;
        SupportRequest entity;
        if (r.Company)
            entity = SupportRequest.CreateForCompany(r.OwnerId, r.Actor, request.Subject, request.Description, now, request.RecipientTenantId);
        else
        {
            var tenant = await reads.TenantAsync(r.OwnerId, ct) ?? throw new NotFoundException("Association was not found.");
            if (tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED))
                throw new ConflictException("Association support is not available in this status.");
            if (request.RecipientTenantId is not null)
                throw new ApplicationValidationException("Association requests are sent to BizConnect.");
            entity = SupportRequest.Create(r.OwnerId, r.Actor, request.Subject, request.Description, now);
        }

        writes.Add(entity);
        var files = SupportFiles.NormalizeMany(request.Files);
        var activity = SupportRules.Activity(entity, r.Actor, r.Company ? "BUSINESS" : "AA", "CREATED", r.Company ? "Doanh nghiệp đã gửi yêu cầu hỗ trợ." : "Hiệp hội đã gửi yêu cầu hỗ trợ.", now);
        writes.Add(activity.Message);
        writes.Add(activity.Notice);
        foreach (var file in files)
        {
            var id = Guid.NewGuid();
            var stored = await storage.PutAsync("support", entity.SupportRequestId, id, file.Content, ct);
            writes.Add(new SupportAttachment { AttachmentId = id, SupportRequestId = entity.SupportRequestId, MessageId = activity.Message.MessageId, UploadedByAccountId = r.Actor, FileName = file.FileName, ContentType = file.ContentType, ObjectKey = stored.ObjectKey, ChecksumSha256 = stored.ChecksumSha256, Size = stored.Size, CreatedAt = now });
        }

        await writes.SaveAsync(ct);
        var view = SupportRules.View(entity);
        return r.Company ? view with
        {
            RecipientName = entity.RecipientTenantId is { } recipient ? await reads.RecipientNameAsync(recipient, ct) : null
        }

        : view;
    }
}
