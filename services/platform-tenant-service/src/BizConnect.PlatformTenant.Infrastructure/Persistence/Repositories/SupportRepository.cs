using BizConnect.Storage;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class SupportRepository(PlatformTenantDbContext db, IPrivateFileStorage storage) : ISupportRepository
{
    public async Task<SupportRequestResponse> CreateAsync(Guid tenantId, Guid requesterId, CreateSupportRequest request, DateTimeOffset now, CancellationToken ct)
    {
        var tenant = await db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId, ct)
            ?? throw new NotFoundException("Association was not found.");
        if (tenant.Status is not (TenantStatus.ACTIVE or TenantStatus.SUSPENDED)) throw new ConflictException("Association support is not available in this status.");
        if (request.RecipientTenantId is not null) throw new ApplicationValidationException("Association requests are sent to BizConnect.");
        var entity = SupportRequest.Create(tenantId, requesterId, request.Subject, request.Description, now);
        db.SupportRequests.Add(entity);
        await AddInitialMessageAsync(entity, requesterId, "AA", "Hiệp hội đã gửi yêu cầu hỗ trợ.", request.Files, now, ct);
        await db.SaveChangesAsync(ct);
        return Map(entity);
    }
    public async Task<SupportRequestResponse> CreateForCompanyAsync(Guid companyId, Guid requesterId, CreateSupportRequest request, DateTimeOffset now, CancellationToken ct)
    {
        var entity = SupportRequest.CreateForCompany(companyId, requesterId, request.Subject, request.Description, now, request.RecipientTenantId);
        db.SupportRequests.Add(entity);
        await AddInitialMessageAsync(entity, requesterId, "BUSINESS", "Doanh nghiệp đã gửi yêu cầu hỗ trợ.", request.Files, now, ct);
        await db.SaveChangesAsync(ct);
        return await WithRecipientAsync(entity, ct);
    }
    private async Task AddInitialMessageAsync(SupportRequest entity, Guid actor, string role, string body,
        IReadOnlyList<SupportAttachmentFile> files, DateTimeOffset now, CancellationToken ct)
    {
        var validated = SupportFiles.NormalizeMany(files);
        var message = SupportConversationRepository.AddActivity(db, entity, actor, role, "CREATED", body, now);
        foreach (var file in validated)
        {
            var id=Guid.NewGuid();var stored=await storage.PutAsync("support",entity.SupportRequestId,id,file.Content,ct);
            db.SupportAttachments.Add(new SupportAttachment {
                AttachmentId=id, SupportRequestId=entity.SupportRequestId, MessageId=message.MessageId,
                UploadedByAccountId=actor, FileName=file.FileName, ContentType=file.ContentType,
                ObjectKey=stored.ObjectKey, ChecksumSha256=stored.ChecksumSha256, Size=stored.Size, CreatedAt=now
            });
        }
    }

    private async Task<SupportRequestResponse> WithRecipientAsync(SupportRequest entity, CancellationToken ct) => Map(entity) with {
        RecipientName = entity.RecipientTenantId is { } recipient ? await db.TenantProfiles.Where(x => x.TenantId == recipient).Select(x => x.DisplayName).SingleOrDefaultAsync(ct) : null
    };
    public async Task<SupportRequestResponse?> GetCompanyRequestAsync(Guid companyId, Guid id, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.RequesterCompanyId == companyId && x.SupportRequestId == id, ct);
        return row is null ? null : await WithRecipientAsync(row, ct);
    }
    public async Task<SupportRequestResponse?> GetTenantRequestAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.SupportRequestId == id, ct);
        return row is null ? null : Map(row);
    }
    public async Task<SupportRequestResponse?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.SupportRequestId == id && x.RecipientTenantId == null, ct);
        return row is null ? null : Map(row);
    }
    internal static SupportRequestResponse Map(SupportRequest row) => new(row.SupportRequestId, row.TenantId, row.RequesterAccountId,
        row.Subject, row.Description, row.Status, row.CreatedAt, row.ResolvedAt, row.Version, row.ResolutionText, row.RequesterCompanyId, row.RecipientTenantId);
}
