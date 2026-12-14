using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Documents;
public static class RegistrationDocumentViews
{
    public static async Task<IReadOnlyList<RegistrationDocumentView>> ReadAsync(ICompanyDataStore store, Guid registrationId, CancellationToken ct, bool includeHistory = false)
    {
        var docs = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == registrationId && (includeHistory || x.RemovedAt == null), ct);
        var registration = await store.FindAsync<BusinessRegistration>(x => x.RegistrationId == registrationId, ct);
        var submittedAt = registration is null ? null : await DocumentEvidence.LastSubmissionAsync(store, registration, ct);
        var codes = docs.Select(x => x.DocumentType).ToArray();
        var types = (await store.ListAsync<RegistrationDocumentType>(x => codes.Contains(x.Code), ct)).ToDictionary(x => x.Code);
        return docs.OrderBy(x => x.UploadedAt).ThenBy(x => x.DocumentId).Select(x =>
        {
            if (!types.TryGetValue(x.DocumentType, out var type))
                throw new BusinessException(503, "DOCUMENT_TYPE_CATALOG_UNAVAILABLE");
            return new RegistrationDocumentView(x.DocumentId, x.DocumentType, type.Name, type.IsRequired, x.FileName, x.ContentType, x.UploadedAt, submittedAt is { } at && x.UploadedAt <= at, x.RemovedAt);
        }).ToArray();
    }
}
