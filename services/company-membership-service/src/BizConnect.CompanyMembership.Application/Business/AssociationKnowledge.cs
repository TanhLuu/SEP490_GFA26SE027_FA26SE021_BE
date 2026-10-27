using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed record AssociationKnowledgeOptions(long MaxFileBytes, int MaxDocumentsPerTenant,
    IReadOnlyList<string> AllowedFileTypes, long RequestOverheadBytes, TimeSpan ProcessingLease, int MaxPages, int CharactersPerPage = 3000);
public sealed record KnowledgeIngestResult(int ExtractedCharacterCount, int? PageCount, string DetectedFileType);
public sealed record KnowledgeDocumentView(Guid DocumentId, Guid TenantId, string Title, string OriginalFileName,
    string? DetectedFileType, int CharacterCount, int? PageCount, int SourceVersion, KnowledgeDocumentStatus Status, string? FailureCode,
    Guid UploadedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version, bool HasOriginalFile)
{
    public static KnowledgeDocumentView From(AssociationKnowledgeDocument x) => new(x.DocumentId, x.TenantId,
        x.Title, x.OriginalFileName, x.DetectedFileType, x.CharacterCount, x.PageCount, x.SourceVersion, x.Status,
        x.FailureCode, x.UploadedBy, x.CreatedAt, x.UpdatedAt, x.Version, x.HasOriginalFile);
}
public sealed record KnowledgeFileDownload(byte[] Content, string ContentType, string FileName);
public interface IAiKnowledgeClient
{
    Task<KnowledgeIngestResult> UploadAsync(Guid tenant, Guid document, int version, string title, string filename,
        string contentType, Stream stream, CancellationToken ct);
    Task SetActiveAsync(Guid tenant, Guid document, int sourceVersion, bool active, CancellationToken ct);
    /// <summary>Removes every version of the document, with its passages and vectors, from AI. Idempotent.</summary>
    Task PurgeAsync(Guid tenant, Guid document, CancellationToken ct);
}
public sealed class AiPolicyInput
{
    [Required, StringLength(4000)] public string Disclaimer { get; init; } = "";
    [StringLength(4000)] public string? NoEvidenceMessage { get; init; }
    [Range(0, long.MaxValue)] public long? Version { get; init; }
}
public sealed record AiPolicyView(string Disclaimer, string NoEvidenceMessage, bool Inherited, long? Version);

public sealed class AssociationKnowledgeService(ICompanyStore store, IBusinessActor actor, IAiKnowledgeClient client,
    AssociationKnowledgeOptions options, TimeProvider clock)
{
    public Task<AiPolicyView> ResolvePolicyAsync(Guid? tenant, CancellationToken ct) => ResolvePolicyAsync(store, tenant, ct);
    public static async Task<AiPolicyView> ResolvePolicyAsync(ICompanyStore store, Guid? tenant, CancellationToken ct)
    {
        var own = tenant is { } id ? await store.FindAsync<AssociationAiPolicy>(x => x.TenantId == id, ct) : null;
        var platform = await store.FindAsync<AssociationAiPolicy>(x => x.ScopeKey == "PLATFORM", ct)
            ?? throw new BusinessException(503, "AI_POLICY_NOT_CONFIGURED");
        var effective = own ?? platform;
        return new(effective.Disclaimer, effective.NoEvidenceMessage, tenant is not null && own is null,
            tenant is null ? platform.Version : own?.Version);
    }
    public async Task<AiPolicyView> PolicyAsync(Guid tenant, Guid? company, CancellationToken ct)
    {
        if (company is { } id)
        {
            await actor.OwnerAsync(id, ct);
            var now = clock.GetUtcNow();
            Rules.Require(await store.FindAsync<Membership>(x => x.CompanyId == id && x.TenantId == tenant
                && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now)
                && (x.EndsAt == null || x.EndsAt > now), ct) is not null,
                403, "MEMBERSHIP_NOT_ACTIVE");
        }
        else await actor.AssociationAsync(tenant, ct);
        return await ResolvePolicyAsync(tenant, ct);
    }
    public Task<AiPolicyView> SavePolicyAsync(Guid tenant, AiPolicyInput input, CancellationToken ct) =>
        store.SerializedAsync<AiPolicyView>(tenant, async () =>
        {
            await actor.AssociationAsync(tenant, ct);
            var key = tenant.ToString("D");
            var row = await store.FindAsync<AssociationAiPolicy>(x => x.ScopeKey == key, ct);
            var defaults = await ResolvePolicyAsync(null, ct);
            if (row is not null) Rules.Version(row.Version, input.Version);
            row ??= new AssociationAiPolicy { ScopeKey = key, TenantId = tenant };
            if (await store.FindAsync<AssociationAiPolicy>(x => x.ScopeKey == key, ct) is null) store.Add(row);
            row.Disclaimer = input.Disclaimer.Trim(); row.NoEvidenceMessage = input.NoEvidenceMessage?.Trim() ?? defaults.NoEvidenceMessage;
            Rules.Require(!string.IsNullOrWhiteSpace(row.NoEvidenceMessage), 400, "INVALID_AI_POLICY");
            row.UpdatedAt = clock.GetUtcNow(); await store.SaveAsync(ct);
            return new(row.Disclaimer, row.NoEvidenceMessage, false, row.Version);
        }, ct);
    public Task<bool> ResetPolicyAsync(Guid tenant, long version, CancellationToken ct) =>
        store.SerializedAsync(tenant, async () =>
        {
            await actor.AssociationAsync(tenant, ct);
            var row = await store.FindAsync<AssociationAiPolicy>(x => x.TenantId == tenant, ct);
            if (row is not null) { Rules.Version(row.Version, version); store.Remove(row); await store.SaveAsync(ct); }
            return true;
        }, ct);
    public async Task<object> LimitsAsync(Guid tenant, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return new { options.MaxFileBytes, options.MaxDocumentsPerTenant, options.AllowedFileTypes, options.MaxPages, options.CharactersPerPage };
    }
    public async Task<IReadOnlyList<KnowledgeDocumentView>> DocumentsAsync(Guid tenant, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return (await store.KnowledgeDocumentsAsync(tenant, ct))
            .OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.DocumentId).ToArray();
    }
    public async Task<KnowledgeFileDownload> DownloadAsync(Guid tenant, Guid document, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct)
            ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
        var content = row.OriginalFileContent ?? throw new BusinessException(409, "KNOWLEDGE_DOCUMENT_ORIGINAL_UNAVAILABLE");
        var type = Path.GetExtension(row.OriginalFileName).ToLowerInvariant() switch
        {
            ".txt" => "text/plain",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            _ => "application/octet-stream",
        };
        return new(content, type, row.OriginalFileName);
    }
    public void ValidateUpload(string title, string filename, long bytes)
    {
        Rules.Require(!string.IsNullOrWhiteSpace(title) && title.Length <= 256, 400, "KNOWLEDGE_DOCUMENT_INVALID");
        Rules.Require(bytes > 0 && bytes <= options.MaxFileBytes, 413, "KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE");
        Rules.Require(filename.Length is > 0 and <= 255 && Path.GetFileName(filename) == filename
            && !filename.Contains('\\') && !filename.Any(char.IsControl)
            && options.AllowedFileTypes.Contains(Path.GetExtension(filename).ToLowerInvariant()), 415, "KNOWLEDGE_DOCUMENT_TYPE_NOT_ALLOWED");
    }
    public async Task<AssociationKnowledgeDocument> UploadAsync(Guid tenant, Guid? document, long? version, string title,
        string filename, string contentType, long bytes, Stream stream, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); ValidateUpload(title, filename, bytes);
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
        var pending = await store.SerializedAsync(tenant, async () =>
        {
            var row = document is { } id ? await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == id, ct)
                ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND")
                : new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, CreatedAt = clock.GetUtcNow() };
            if (document is not null) Rules.Version(row.Version, version);
            Rules.Require(!Deleting(row), 409, "KNOWLEDGE_DOCUMENT_DELETING");
            Rules.Require(row.Status != KnowledgeDocumentStatus.PROCESSING || row.UpdatedAt + options.ProcessingLease <= clock.GetUtcNow(),
                409, "KNOWLEDGE_DOCUMENT_PROCESSING");
            if (document is null)
                Rules.Require(await store.CountAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant, ct) < options.MaxDocumentsPerTenant,
                    409, "KNOWLEDGE_DOCUMENT_LIMIT_REACHED");
            row.Title = title.Trim(); row.OriginalFileName = filename; row.Status = KnowledgeDocumentStatus.PROCESSING;
            row.OriginalFileContent = originalContent;
            row.SourceVersion = checked(row.SourceVersion + 1); row.FailureCode = null; row.UploadedBy = actor.AccountId;
            row.UpdatedAt = clock.GetUtcNow(); if (document is null) store.Add(row);
            await store.SaveAsync(ct); return row;
        }, ct);
        var pendingVersion = pending.Version; var sourceVersion = pending.SourceVersion;
        try
        {
            using var ingestStream = new MemoryStream(originalContent, writable: false);
            var result = await client.UploadAsync(tenant, pending.DocumentId, sourceVersion, pending.Title, filename, contentType, ingestStream, ct);
            return await store.SerializedAsync(tenant, async () =>
            {
                var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == pending.DocumentId, ct)
                    ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
                Rules.Version(row.Version, pendingVersion);
                Rules.Require(row.SourceVersion == sourceVersion, 409, "CONCURRENCY_CONFLICT");
                row.CharacterCount = result.ExtractedCharacterCount; row.PageCount = result.PageCount;
                row.DetectedFileType = result.DetectedFileType; row.Status = KnowledgeDocumentStatus.ACTIVE; row.FailureCode = null;
                row.UpdatedAt = clock.GetUtcNow(); await store.SaveAsync(ct); return row;
            }, ct);
        }
        catch (BusinessException error)
        {
            await FailAsync(tenant, pending.DocumentId, sourceVersion, error.Code, CancellationToken.None);
            throw;
        }
        catch (OperationCanceledException)
        {
            await FailAsync(tenant, pending.DocumentId, sourceVersion, "KNOWLEDGE_DOCUMENT_UPLOAD_INTERRUPTED", CancellationToken.None);
            throw;
        }
    }
    private Task<bool> FailAsync(Guid tenant, Guid document, int sourceVersion, string code, CancellationToken ct) =>
        store.SerializedAsync(tenant, async () =>
        {
            var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct);
            if (row is not null && row.SourceVersion == sourceVersion && row.Status == KnowledgeDocumentStatus.PROCESSING)
            { row.Status = KnowledgeDocumentStatus.FAILED; row.FailureCode = code; row.UpdatedAt = clock.GetUtcNow(); await store.SaveAsync(ct); }
            return true;
        }, ct);
    public async Task<AssociationKnowledgeDocument> SetActiveAsync(Guid tenant, Guid document, long version, bool active, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        var previousStatus = KnowledgeDocumentStatus.PROCESSING;
        var pending = await store.SerializedAsync(tenant, async () =>
        {
            var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct)
                ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
            Rules.Version(row.Version, version);
            Rules.Require(!Deleting(row), 409, "KNOWLEDGE_DOCUMENT_DELETING");
            Rules.Require(row.Status is KnowledgeDocumentStatus.ACTIVE or KnowledgeDocumentStatus.INACTIVE || !active && row.Status == KnowledgeDocumentStatus.FAILED, 409, "KNOWLEDGE_DOCUMENT_NOT_READY");
            previousStatus = row.Status;
            row.Status = KnowledgeDocumentStatus.PROCESSING; row.UpdatedAt = clock.GetUtcNow(); await store.SaveAsync(ct); return row;
        }, ct);
        var pendingVersion = pending.Version; var sourceVersion = pending.SourceVersion;
        try
        {
            await client.SetActiveAsync(tenant, document, sourceVersion, active, ct);
            return await store.SerializedAsync(tenant, async () =>
            {
                var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct)
                    ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
                Rules.Version(row.Version, pendingVersion);
                Rules.Require(row.SourceVersion == sourceVersion, 409, "CONCURRENCY_CONFLICT");
                row.Status = active ? KnowledgeDocumentStatus.ACTIVE : KnowledgeDocumentStatus.INACTIVE; row.FailureCode = null; row.UpdatedAt = clock.GetUtcNow();
                await store.SaveAsync(ct); return row;
            }, ct);
        }
        catch (BusinessException error)
        { await RestoreActivationAsync(tenant, document, sourceVersion, pendingVersion, previousStatus, error.Code); throw; }
        catch (OperationCanceledException)
        { await RestoreActivationAsync(tenant, document, sourceVersion, pendingVersion, previousStatus, "AI_DOCUMENT_SYNC_UNAVAILABLE"); throw; }
        catch (Exception)
        { await RestoreActivationAsync(tenant, document, sourceVersion, pendingVersion, previousStatus, "AI_DOCUMENT_SYNC_UNAVAILABLE"); throw; }
    }
    /// <summary>Marks a document being permanently deleted; it is INACTIVE, so it already left the answer sources.</summary>
    public const string DeletePending = "KNOWLEDGE_DOCUMENT_DELETE_PENDING";
    /// <summary>AI removal failed: the document stays (INACTIVE) and can only be deleted again.</summary>
    public const string DeleteIncomplete = "KNOWLEDGE_DOCUMENT_DELETE_INCOMPLETE";
    private static bool Deleting(AssociationKnowledgeDocument row) => row.FailureCode is DeletePending or DeleteIncomplete;

    /// <summary>Permanently deletes a document: first it leaves the answer sources (INACTIVE), then AI removes every
    /// version with its passages and vectors, and only then the row and its original file are removed, which frees a
    /// place in the limit. If AI fails the document stays, marked incomplete, and the deletion can be retried; it is
    /// never reported deleted while data remains. Conversation messages already written are kept.</summary>
    public async Task DeleteAsync(Guid tenant, Guid document, long version, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        await store.SerializedAsync(tenant, async () =>
        {
            var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct)
                ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
            Rules.Version(row.Version, version);
            Rules.Require(row.Status != KnowledgeDocumentStatus.PROCESSING || row.UpdatedAt + options.ProcessingLease <= clock.GetUtcNow(),
                409, "KNOWLEDGE_DOCUMENT_PROCESSING");
            row.Status = KnowledgeDocumentStatus.INACTIVE; row.FailureCode = DeletePending; row.UpdatedAt = clock.GetUtcNow();
            await store.SaveAsync(ct); return true;
        }, ct);
        try
        {
            await client.PurgeAsync(tenant, document, ct);
        }
        catch (Exception error) when (error is BusinessException or OperationCanceledException or HttpRequestException)
        {
            await store.SerializedAsync(tenant, async () =>
            {
                var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, CancellationToken.None);
                if (row is not null && Deleting(row))
                { row.FailureCode = DeleteIncomplete; row.UpdatedAt = clock.GetUtcNow(); await store.SaveAsync(CancellationToken.None); }
                return true;
            }, CancellationToken.None);
            if (error is OperationCanceledException && ct.IsCancellationRequested) throw;
            throw new BusinessException(503, DeleteIncomplete);
        }
        try
        {
            await store.SerializedAsync(tenant, async () =>
            {
                var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, CancellationToken.None);
                if (row is not null && Deleting(row)) { store.Remove(row); await store.SaveAsync(CancellationToken.None); }
                return true;
            }, CancellationToken.None);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // AI already removed the data (and left its tombstone). The row keeps its "delete pending" mark, so the
            // administrator sees an unfinished deletion and retrying completes it: the AI purge is idempotent.
            throw new BusinessException(503, DeleteIncomplete);
        }
    }

    // An unsuccessful activation does not discard a previously indexed document. Keep the last
    // confirmed state so the administrator can reload and retry the same idempotent AI command.
    private Task<bool> RestoreActivationAsync(Guid tenant, Guid document, int sourceVersion, long pendingVersion,
        KnowledgeDocumentStatus previousStatus, string failureCode) => store.SerializedAsync(tenant, async () =>
        {
            var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, CancellationToken.None);
            if (row is not null && row.SourceVersion == sourceVersion && row.Version == pendingVersion && row.Status == KnowledgeDocumentStatus.PROCESSING)
            {
                row.Status = previousStatus; row.FailureCode = failureCode; row.UpdatedAt = clock.GetUtcNow();
                await store.SaveAsync(CancellationToken.None);
            }
            return true;
        }, CancellationToken.None);
}
