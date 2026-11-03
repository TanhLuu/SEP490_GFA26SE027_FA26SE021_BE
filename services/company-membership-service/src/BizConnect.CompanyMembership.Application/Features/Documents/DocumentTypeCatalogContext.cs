using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
public abstract class DocumentTypeCatalogContext(ICompanyDataStore store, IBusinessActor actor, ICompanyQueryStore queries, MediatR.ISender mediator, BizConnect.Caching.IReadCache? cache = null)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly ICompanyQueryStore queries = queries;
    protected readonly MediatR.ISender mediator = mediator;
    protected readonly BizConnect.Caching.IReadCache? cache = cache;
    public static readonly Guid LockId = Guid.Parse("b836c745-9d49-4a54-8578-02f5d1ad0000");
    protected async Task<RegistrationDocumentType> FindAsync(Guid id, CancellationToken ct) => await store.FindAsync<RegistrationDocumentType>(x => x.DocumentTypeId == id, ct) ?? throw new BusinessException(404, "DOCUMENT_TYPE_NOT_FOUND");
    /// <summary>An active type shown to businesses (registration, verification and change requests).</summary>
    public static async Task<RegistrationDocumentType> RequireActiveAsync(ICompanyDataStore store, string code, CancellationToken ct) => await store.FindAsync<RegistrationDocumentType>(x => x.Code == code && x.Status == ActiveStatus.ACTIVE && x.ForBusiness, ct) ?? throw new BusinessException(409, "DOCUMENT_TYPE_NOT_ACTIVE");
}
