using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Documents;
public static class DocumentEvidence
{
    public const int MaximumDocuments = 20;
    /// <summary>A document type takes several files (both sides of an ID card, a multi-page licence).</summary>
    public const int MaximumFilesPerType = 5;
    public const long MaximumTotalBytes = 50L * 1024 * 1024;
    /// <summary>Limits apply to all current files, including those retained from prior submissions.</summary>
    public static async Task EnsureUploadLimitAsync(ICompanyDataStore store, IDocumentStorage storage, Guid id, DocumentDownload incoming, CancellationToken ct)
    {
        var docs = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.RemovedAt == null, ct);
        Rules.Require(docs.Count < MaximumDocuments, 400, "REGISTRATION_DOCUMENT_COUNT_LIMIT");
        long bytes = incoming.Bytes.LongLength;
        foreach (var doc in docs)
        {
            bytes += (await storage.ReadAsync("registration", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct)).Bytes.LongLength;
            Rules.Require(bytes <= MaximumTotalBytes, 400, "REGISTRATION_DOCUMENT_TOTAL_LIMIT");
        }

        Rules.Require(bytes <= MaximumTotalBytes, 400, "REGISTRATION_DOCUMENT_TOTAL_LIMIT");
    }

    // SubmittedAt is the first submission. Later submissions are recorded in the transition history.
    public static async Task<DateTimeOffset?> LastSubmissionAsync(ICompanyDataStore store, BusinessRegistration registration, CancellationToken ct)
    {
        var submissions = await store.ListAsync<BusinessRegistrationHistory>(
            x => x.RegistrationId == registration.RegistrationId && x.ToStatus == BusinessRegistrationStatus.SUBMITTED, ct);
        return submissions.Select(x => (DateTimeOffset?)x.ChangedAt).Append(registration.SubmittedAt).Max();
    }

    public static async Task<RegistrationDocumentChecklist> ChecklistAsync(ICompanyDataStore store, Guid id, CancellationToken ct)
    {
        var types = (await store.ListAsync<RegistrationDocumentType>(x => x.Status == ActiveStatus.ACTIVE && x.ForBusiness, ct)).OrderByDescending(x => x.IsRequired).ThenBy(x => x.Name).ThenBy(x => x.Code).ToArray();
        var docs = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.RemovedAt == null, ct);
        var codes = docs.Select(x => x.DocumentType).ToHashSet();
        var required = types.Where(x => x.IsRequired).ToArray();
        var missing = required.Where(x => !codes.Contains(x.Code)).Select(x => new DocumentTypeRequirement(x.Code, x.Name)).ToArray();
        return new(types, missing, missing.Length == 0);
    }

    public static async Task RegistrationAsync(ICompanyDataStore store, IDocumentStorage storage, Guid id, CancellationToken ct)
    {
        var checklist = await ChecklistAsync(store, id, ct);
        Rules.Require(checklist.IsComplete, 400, "REGISTRATION_DOCUMENTS_REQUIRED");
        var docs = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == id && x.RemovedAt == null, ct);
        Rules.Require(docs.Count <= MaximumDocuments, 400, "REGISTRATION_DOCUMENT_COUNT_LIMIT");
        Rules.Require(docs.GroupBy(x => x.DocumentType).All(group => group.Count() <= MaximumFilesPerType), 409, "DOCUMENT_TYPE_FILE_LIMIT_REACHED");
        long bytes = 0;
        foreach (var doc in docs)
        {
            var file = await storage.ReadAsync("registration", id, doc.ObjectKey, doc.ChecksumSha256, doc.FileName, ct);
            bytes += file.Bytes.LongLength;
            Rules.Require(bytes <= MaximumTotalBytes, 400, "REGISTRATION_DOCUMENT_TOTAL_LIMIT");
        }
    }
}
