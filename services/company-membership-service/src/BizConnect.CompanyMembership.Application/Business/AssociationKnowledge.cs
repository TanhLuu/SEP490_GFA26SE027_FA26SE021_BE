using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed record AssociationKnowledgeOptions(long MaxFileBytes, int MaxDocumentsPerTenant,
    IReadOnlyList<string> AllowedFileTypes, long RequestOverheadBytes, TimeSpan ProcessingLease, int MaxPages);
public sealed record KnowledgeIngestResult(int ExtractedCharacterCount, int? PageCount, string DetectedFileType);
public interface IAiKnowledgeClient
{
    Task<KnowledgeIngestResult> UploadAsync(Guid tenant, Guid document, int version, string title, string filename,
        string contentType, Stream stream, CancellationToken ct);
    Task SetActiveAsync(Guid tenant, Guid document, int sourceVersion, bool active, CancellationToken ct);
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
    public async Task<IReadOnlyList<KnowledgeDocumentCategory>> CategoriesAsync(Guid tenant, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return (await store.ListAsync<KnowledgeDocumentCategory>(_ => true, ct)).OrderBy(x => x.DisplayOrder).ThenBy(x => x.Code).ToArray();
    }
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
        return new { options.MaxFileBytes, options.MaxDocumentsPerTenant, options.AllowedFileTypes, options.MaxPages };
    }
    public async Task<IReadOnlyList<AssociationKnowledgeDocument>> DocumentsAsync(Guid tenant, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return (await store.ListAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant, ct))
            .OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.DocumentId).ToArray();
    }
    public void ValidateUpload(string title, string category, string filename, long bytes)
    {
        Rules.Require(!string.IsNullOrWhiteSpace(title) && title.Length <= 256 && !string.IsNullOrWhiteSpace(category),
            400, "KNOWLEDGE_DOCUMENT_INVALID");
        Rules.Require(bytes > 0 && bytes <= options.MaxFileBytes, 413, "KNOWLEDGE_DOCUMENT_FILE_TOO_LARGE");
        Rules.Require(filename.Length is > 0 and <= 255 && Path.GetFileName(filename) == filename
            && !filename.Contains('\\') && !filename.Any(char.IsControl)
            && options.AllowedFileTypes.Contains(Path.GetExtension(filename).ToLowerInvariant()), 415, "KNOWLEDGE_DOCUMENT_TYPE_NOT_ALLOWED");
    }
    public async Task<AssociationKnowledgeDocument> UploadAsync(Guid tenant, Guid? document, long? version, string title,
        string category, string filename, string contentType, long bytes, Stream stream, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct); ValidateUpload(title, category, filename, bytes);
        var pending = await store.SerializedAsync(tenant, async () =>
        {
            Rules.Require(await store.FindAsync<KnowledgeDocumentCategory>(x => x.Code == category && x.Status == ActiveStatus.ACTIVE, ct)
                is not null, 400, "KNOWLEDGE_CATEGORY_NOT_AVAILABLE");
            var row = document is { } id ? await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == id, ct)
                ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND")
                : new AssociationKnowledgeDocument { DocumentId = Guid.NewGuid(), TenantId = tenant, CreatedAt = clock.GetUtcNow() };
            if (document is not null) Rules.Version(row.Version, version);
            Rules.Require(row.Status != "PROCESSING" || row.UpdatedAt + options.ProcessingLease <= clock.GetUtcNow(),
                409, "KNOWLEDGE_DOCUMENT_PROCESSING");
            if (document is null || row.Status is "FAILED" or "INACTIVE")
                Rules.Require(await store.CountAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant
                    && (x.Status == "ACTIVE" || x.Status == "PROCESSING"), ct) < options.MaxDocumentsPerTenant,
                    409, "KNOWLEDGE_DOCUMENT_LIMIT_REACHED");
            row.Title = title.Trim(); row.Category = category; row.OriginalFileName = filename; row.Status = "PROCESSING";
            row.SourceVersion = checked(row.SourceVersion + 1); row.FailureCode = null; row.UploadedBy = actor.AccountId;
            row.UpdatedAt = clock.GetUtcNow(); if (document is null) store.Add(row);
            await store.SaveAsync(ct); return row;
        }, ct);
        var pendingVersion = pending.Version; var sourceVersion = pending.SourceVersion;
        try
        {
            var result = await client.UploadAsync(tenant, pending.DocumentId, sourceVersion, pending.Title, filename, contentType, stream, ct);
            return await store.SerializedAsync(tenant, async () =>
            {
                var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == pending.DocumentId, ct)
                    ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
                Rules.Version(row.Version, pendingVersion);
                Rules.Require(row.SourceVersion == sourceVersion, 409, "CONCURRENCY_CONFLICT");
                row.CharacterCount = result.ExtractedCharacterCount; row.PageCount = result.PageCount;
                row.DetectedFileType = result.DetectedFileType; row.Status = "ACTIVE"; row.FailureCode = null;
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
            if (row is not null && row.SourceVersion == sourceVersion && row.Status == "PROCESSING")
            { row.Status = "FAILED"; row.FailureCode = code; row.UpdatedAt = clock.GetUtcNow(); await store.SaveAsync(ct); }
            return true;
        }, ct);
    public async Task<AssociationKnowledgeDocument> SetActiveAsync(Guid tenant, Guid document, long version, bool active, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        var previousStatus = "";
        var pending = await store.SerializedAsync(tenant, async () =>
        {
            var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, ct)
                ?? throw new BusinessException(404, "KNOWLEDGE_DOCUMENT_NOT_FOUND");
            Rules.Version(row.Version, version);
            Rules.Require(row.Status is "ACTIVE" or "INACTIVE" || !active && row.Status == "FAILED", 409, "KNOWLEDGE_DOCUMENT_NOT_READY");
            if (active && row.Status != "ACTIVE")
                Rules.Require(await store.CountAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant
                    && (x.Status == "ACTIVE" || x.Status == "PROCESSING"), ct) < options.MaxDocumentsPerTenant,
                    409, "KNOWLEDGE_DOCUMENT_LIMIT_REACHED");
            previousStatus = row.Status;
            row.Status = "PROCESSING"; row.UpdatedAt = clock.GetUtcNow(); await store.SaveAsync(ct); return row;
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
                row.Status = active ? "ACTIVE" : "INACTIVE"; row.FailureCode = null; row.UpdatedAt = clock.GetUtcNow();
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
    // An unsuccessful activation does not discard a previously indexed document. Keep the last
    // confirmed state so the administrator can reload and retry the same idempotent AI command.
    private Task<bool> RestoreActivationAsync(Guid tenant, Guid document, int sourceVersion, long pendingVersion,
        string previousStatus, string failureCode) => store.SerializedAsync(tenant, async () =>
        {
            var row = await store.FindAsync<AssociationKnowledgeDocument>(x => x.TenantId == tenant && x.DocumentId == document, CancellationToken.None);
            if (row is not null && row.SourceVersion == sourceVersion && row.Version == pendingVersion && row.Status == "PROCESSING")
            {
                row.Status = previousStatus; row.FailureCode = failureCode; row.UpdatedAt = clock.GetUtcNow();
                await store.SaveAsync(CancellationToken.None);
            }
            return true;
        }, CancellationToken.None);
}
