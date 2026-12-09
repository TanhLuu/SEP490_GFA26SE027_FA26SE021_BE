using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeUpload;
public sealed class KnowledgeUploadCommandHandler(AssociationKnowledgeActions actions, ICompanyDataStore store, IBusinessActor actor, IAiKnowledgeClient client, IAssociationKnowledgeOptions options, TimeProvider clock, ICompanyQueryStore queries) : IRequestHandler<KnowledgeUploadCommand, KnowledgeDocumentView>
{
    public async Task<KnowledgeDocumentView> Handle(KnowledgeUploadCommand request, CancellationToken ct)
    {
        var r = await HandleCoreAsync(request, ct);
        return KnowledgeDocumentView.From(r);
    }

    private async Task<AssociationKnowledgeDocument> HandleCoreAsync(KnowledgeUploadCommand request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var document = request.document;
        var version = request.version;
        var title = request.title;
        var filename = request.filename;
        var contentType = request.contentType;
        var bytes = request.bytes;
        var stream = request.stream;
        await actor.AssociationAsync(tenant, ct);
        await actions.KnowledgeValidateUploadAsync(title, filename, bytes, default);
        // Retain the exact bytes, including text encoding and DOCX formatting. Bound the
        // actual stream too; never rely on a caller-supplied length to allocate/read freely.
        using var original = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            Rules.Require(original.Length + read <= options.MaxFileBytes, 413, "KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE");
            await original.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        Rules.Require(original.Length == bytes, 400, "KNOWLEDGE_DOCUMENT_INVALID");
        var originalContent = original.ToArray();
        // A file that cannot be extracted must not overwrite the current original or version.
        {
            using var preview = new MemoryStream(originalContent, writable: false);
            await client.PreviewAsync(tenant, document ?? Guid.NewGuid(), 1, title, filename, preview, ct);
        }
        var pending = await store.SerializedAsync(tenant, async () =>
        {
            var row = document is { } id ? await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == id, ct) ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND") : new AssociationKnowledgeDocument
            {
                DocumentId = Guid.NewGuid(),
                TenantId = tenant,
                CreatedAt = clock.GetUtcNow()
            };
            if (document is not null)
                Rules.Version(row.Version, version);
            Rules.Require(!AssociationKnowledgeActions.Deleting(row), 409, "KNOWLEDGE_DOCUMENT_DELETING");
            Rules.Require(row.Status != KnowledgeDocumentStatus.PROCESSING || row.UpdatedAt + options.ProcessingLease <= clock.GetUtcNow(), 409, "KNOWLEDGE_DOCUMENT_PROCESSING");
            if (document is null)
                Rules.Require(await queries.CountAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant, ct) < options.MaxDocumentsPerTenant, 409, "KNOWLEDGE_DOCUMENT_LIMIT_REACHED");
            row.Title = title.Trim();
            row.OriginalFileName = filename;
            row.Status = KnowledgeDocumentStatus.PROCESSING;
            row.OriginalFileContent = originalContent;
            row.SourceVersion = checked(row.SourceVersion + 1);
            row.FailureCode = null;
            row.UploadedBy = actor.AccountId;
            row.UpdatedAt = clock.GetUtcNow();
            if (document is null)
                store.Add(row);
            await store.SaveAsync(ct);
            return row;
        }, ct);
        var pendingVersion = pending.Version;
        var sourceVersion = pending.SourceVersion;
        try
        {
            using var ingestStream = new MemoryStream(originalContent, writable: false);
            var result = await client.UploadAsync(tenant, pending.DocumentId, sourceVersion, pending.Title, filename, contentType, ingestStream, ct);
            return await store.SerializedAsync(tenant, async () =>
            {
                var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == pending.DocumentId, ct) ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
                Rules.Version(row.Version, pendingVersion);
                Rules.Require(row.SourceVersion == sourceVersion, 409, "CONCURRENCY_CONFLICT");
                row.CharacterCount = result.ExtractedCharacterCount;
                row.PageCount = result.PageCount;
                row.DetectedFileType = result.DetectedFileType;
                row.Status = KnowledgeDocumentStatus.ACTIVE;
                row.FailureCode = null;
                row.UpdatedAt = clock.GetUtcNow();
                await store.SaveAsync(ct);
                return row;
            }, ct);
        }
        catch (BusinessException error)
        {
            await actions.FailAsync(tenant, pending.DocumentId, sourceVersion, error.Code, CancellationToken.None);
            throw;
        }
        catch (OperationCanceledException)
        {
            await actions.FailAsync(tenant, pending.DocumentId, sourceVersion, "KNOWLEDGE_DOCUMENT_UPLOAD_INTERRUPTED", CancellationToken.None);
            throw;
        }
    }
}
