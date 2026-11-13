using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Companies;

/// <summary>
/// The company logo the owner uploads: one PNG/JPEG kept in document storage. The reference is stored as
/// "{objectKey}#{sha256}" in LogoObjectKey so the file can be checked when read; no schema change.
/// </summary>
public sealed class CompanyLogo(CompanyProfileActions actions, ICompanyDataStore store, IDocumentStorage storage, IBusinessActor actor, TimeProvider clock)
{
    public const string Kind = "logo";
    public const int MaximumBytes = 2 * 1024 * 1024;

    /// <summary>The stored file of a logo reference; null for none or an external link.</summary>
    public static (string Key, string Checksum)? Stored(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference) || !reference.StartsWith(Kind + "-", StringComparison.Ordinal))
            return null;
        var parts = reference.Split('#', 2);
        return parts.Length == 2 && parts[1].Length == 64 ? (parts[0], parts[1]) : null;
    }

    public async Task<CompanyView> ReplaceAsync(Guid companyId, string contentType, Stream content, CancellationToken ct)
    {
        Rules.Require(contentType is "image/png" or "image/jpeg", 400, "COMPANY_LOGO_TYPE_NOT_ALLOWED");
        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, ct);
        Rules.Require(buffer.Length is > 0 and <= MaximumBytes, 413, "COMPANY_LOGO_TOO_LARGE");
        await actions.LoadAsync(companyId, true, ct);
        buffer.Position = 0;
        var file = await storage.PutAsync(Kind, companyId, buffer, contentType, ct);
        return await SetAsync(companyId, $"{file.ObjectKey}#{file.ChecksumSha256}", ct);
    }

    public Task<CompanyView> RemoveAsync(Guid companyId, CancellationToken ct) => SetAsync(companyId, null, ct);

    private async Task<CompanyView> SetAsync(Guid companyId, string? reference, CancellationToken ct)
    {
        string? previous = null;
        var company = await store.TransactionAsync(async () =>
        {
            var company = await actions.LoadAsync(companyId, true, ct);
            previous = company.LogoObjectKey;
            var now = clock.GetUtcNow();
            ProfileHistory.Record(store, companyId, "LOGO", previous, reference, ProfileChangeSource.OWNER_EDIT, null, actor.AccountId, now);
            company.LogoObjectKey = reference;
            company.UpdatedAt = now;
            store.Touch(company);
            await store.SaveAsync(ct);
            return company;
        }, ct);
        // The replaced file is no longer referenced; a failed cleanup leaves only an orphan file.
        if (previous != reference && Stored(previous) is { } old)
        {
            try { await storage.DeleteAsync(Kind, companyId, old.Key, ct); }
            catch (Exception error) when (error is not OperationCanceledException) { }
        }

        return CompanyView.From(company);
    }

    /// <summary>The logo file of an active company, for anyone (it is shown wherever the company is).</summary>
    public async Task<DocumentDownload?> ReadAsync(Guid companyId, CancellationToken ct)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct);
        if (company is null || company.Status != CompanyStatus.ACTIVE || Stored(company.LogoObjectKey) is not { } file)
            return null;
        return await storage.ReadAsync(Kind, companyId, file.Key, file.Checksum, "logo", ct);
    }
}
