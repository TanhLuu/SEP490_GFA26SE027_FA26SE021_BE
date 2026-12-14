using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed class DocumentTypeCatalogActions(ICompanyDataStore store, IBusinessActor actor, ICompanyQueryStore queries, BizConnect.Caching.IReadCache? cache = null)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly ICompanyQueryStore queries = queries;
    private readonly BizConnect.Caching.IReadCache? cache = cache;
    public static readonly Guid LockId = Guid.Parse("b836c745-9d49-4a54-8578-02f5d1ad0000");
    public async Task<RegistrationDocumentType> FindAsync(Guid id, CancellationToken ct) => await store.FindAsync<RegistrationDocumentType>(x => x.DocumentTypeId == id, ct) ?? throw new BusinessException(404, "DOCUMENT_TYPE_NOT_FOUND");
    /// <summary>An active type shown to businesses (registration, verification and change requests).</summary>
    /// <summary>Open company requests (waiting or under review) that still ask for the type.</summary>
    public static async Task<int> OpenRequestsAsync(ICompanyDataStore store, string code, CancellationToken ct) =>
        (await store.ListAsync<CompanyVerificationCase>(x => x.Kind == VerificationCaseKind.REVERIFICATION &&
            (x.Status == VerificationCaseStatus.AWAITING_OWNER || x.Status == VerificationCaseStatus.SUBMITTED), ct))
        .Count(x => x.RequestedDocumentTypes.Contains(code, StringComparer.Ordinal));
    public static async Task<RegistrationDocumentType> RequireActiveAsync(ICompanyDataStore store, string code, CancellationToken ct) => await store.FindAsync<RegistrationDocumentType>(x => x.Code == code && x.Status == ActiveStatus.ACTIVE && x.ForBusiness, ct) ?? throw new BusinessException(409, "DOCUMENT_TYPE_NOT_ACTIVE");
}
