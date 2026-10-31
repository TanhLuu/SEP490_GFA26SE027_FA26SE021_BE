using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class DocumentTypeInput
{
    [Required, StringLength(200)] public string Name { get; init; } = "";
    [StringLength(500)] public string? Description { get; init; }
    [Required] public ActiveStatus? Status { get; init; }
    public bool? IsRequired { get; init; }
    public bool? ForBusiness { get; init; }
    public bool? ForAssociation { get; init; }
    public bool? RequiredForAssociation { get; init; }
    [Range(0, long.MaxValue)] public long? Version { get; init; }
}
public sealed class DocumentTypeCatalogService(ICompanyStore store, IBusinessActor actor, BizConnect.Caching.IReadCache? cache = null)
{
    public static readonly Guid LockId = Guid.Parse("b836c745-9d49-4a54-8578-02f5d1ad0000");
    public async Task<MembershipPage<RegistrationDocumentType>> ListAsync(string? search, ActiveStatus? status, int page, int size, CancellationToken ct,
        string? audience = null)
    {
        await actor.SuperAdminAsync(ct); Rules.Page(page, size);
        Rules.Require(search is null || search.Length <= 200, 400, "INVALID_SEARCH");
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        Rules.Require(audience is null or "BUSINESS" or "ASSOCIATION", 400, "INVALID_DOCUMENT_AUDIENCE");
        var term = search?.Trim().ToLowerInvariant() ?? "";
        bool business = audience == "BUSINESS", association = audience == "ASSOCIATION";
        Task<MembershipPage<RegistrationDocumentType>> Source(CancellationToken token) => store.PageAsync<RegistrationDocumentType>(x => (status == null || x.Status == status) &&
            (!business || x.ForBusiness) && (!association || x.ForAssociation) &&
            (term == "" || x.Name.ToLower().Contains(term) || x.Code.ToLower().Contains(term)), x => x.DocumentTypeId, page, size, token);
        return cache is null ? await Source(ct) : await cache.ReadAsync("platform", "document-types", new { term, status, audience, page, size }, 120, Source, ct);
    }

    /// <summary>Active types an association attaches to its legal dossier or change requests (any signed-in caller; no file data).</summary>
    public async Task<IReadOnlyList<AssociationDocumentType>> AssociationTypesAsync(CancellationToken ct) =>
        (await store.ListAsync<RegistrationDocumentType>(x => x.Status == ActiveStatus.ACTIVE && x.ForAssociation, ct))
            .OrderByDescending(x => x.RequiredForAssociation).ThenBy(x => x.Name).ThenBy(x => x.Code)
            .Select(x => new AssociationDocumentType(x.Code, x.Name, x.Description, x.RequiredForAssociation)).ToArray();
    public async Task<RegistrationDocumentType> SaveAsync(Guid? id, DocumentTypeInput input, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var name = input.Name.Trim(); var description = input.Description?.Trim();
        Rules.Require(name.Length is >= 1 and <= 200 && !name.Any(char.IsControl) && (description?.Length ?? 0) <= 500, 400, "INVALID_DOCUMENT_TYPE");
        Rules.Require(input.Status is { } status && Enum.IsDefined(status), 400, "INVALID_STATUS");
        return await store.SerializedAsync(LockId, async () => {
            var item = id is { } existing ? await FindAsync(existing, ct) : new RegistrationDocumentType { DocumentTypeId = Guid.NewGuid() };
            if (id is not null) Rules.Version(item.Version, input.Version);
            var required = input.IsRequired ?? item.IsRequired;
            var forBusiness = input.ForBusiness ?? (id is null || item.ForBusiness);
            var forAssociation = input.ForAssociation ?? item.ForAssociation;
            var requiredForAssociation = input.RequiredForAssociation ?? item.RequiredForAssociation;
            Rules.Require(!required || input.Status == ActiveStatus.ACTIVE, 409, "REQUIRED_DOCUMENT_TYPE_MUST_BE_ACTIVE");
            Rules.Require(!requiredForAssociation || input.Status == ActiveStatus.ACTIVE, 409, "REQUIRED_DOCUMENT_TYPE_MUST_BE_ACTIVE");
            // A type is shown to at least one side; "required" applies only to a side that sees it.
            Rules.Require(input.Status != ActiveStatus.ACTIVE || forBusiness || forAssociation, 400, "DOCUMENT_TYPE_AUDIENCE_REQUIRED");
            Rules.Require(!required || forBusiness, 400, "DOCUMENT_TYPE_REQUIRED_AUDIENCE_MISMATCH");
            Rules.Require(!requiredForAssociation || forAssociation, 400, "DOCUMENT_TYPE_REQUIRED_AUDIENCE_MISMATCH");
            Rules.Require(!(await store.ListAsync<RegistrationDocumentType>(x => x.DocumentTypeId != item.DocumentTypeId && x.Name.ToLower() == name.ToLower(), ct)).Any(), 409, "DOCUMENT_TYPE_NAME_EXISTS");
            if (id is null) { item.Code = "DOC_" + item.DocumentTypeId.ToString("N").ToUpperInvariant(); store.Add(item); }
            item.Name = name; item.Description = string.IsNullOrEmpty(description) ? null : description; item.Status = input.Status!.Value; item.IsRequired = required;
            item.ForBusiness = forBusiness; item.ForAssociation = forAssociation; item.RequiredForAssociation = requiredForAssociation;
            if (id is not null) store.Touch(item);
            await store.SaveAsync(ct); return item;
        }, ct);
    }
    public async Task DeleteAsync(Guid id, VersionCommand input, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        await store.SerializedAsync(LockId, async () => {
            var item = await FindAsync(id, ct); Rules.Version(item.Version, input.Version);
            Rules.Require(!item.IsRequired && !item.RequiredForAssociation, 409, "REQUIRED_DOCUMENT_TYPE_PROTECTED");
            Rules.Require(await store.CountAsync<BusinessRegistrationDocument>(x => x.DocumentType == item.Code, ct) == 0, 409, "DOCUMENT_TYPE_IN_USE");
            store.Remove(item); await store.SaveAsync(ct); return true;
        }, ct);
    }
    private async Task<RegistrationDocumentType> FindAsync(Guid id, CancellationToken ct) =>
        await store.FindAsync<RegistrationDocumentType>(x => x.DocumentTypeId == id, ct) ?? throw new BusinessException(404, "DOCUMENT_TYPE_NOT_FOUND");
    /// <summary>An active type shown to businesses (registration, verification and change requests).</summary>
    public static async Task<RegistrationDocumentType> RequireActiveAsync(ICompanyStore store, string code, CancellationToken ct) =>
        await store.FindAsync<RegistrationDocumentType>(x => x.Code == code && x.Status == ActiveStatus.ACTIVE && x.ForBusiness, ct)
            ?? throw new BusinessException(409, "DOCUMENT_TYPE_NOT_ACTIVE");
}
public sealed record AssociationDocumentType(string Code, string Name, string? Description, bool Required);
public sealed record RegistrationDocumentView(Guid DocumentId, string DocumentType, string DocumentTypeName, bool IsRequired,
    string FileName, string ContentType, DateTimeOffset UploadedAt);
public static class RegistrationDocumentViews
{
    public static async Task<IReadOnlyList<RegistrationDocumentView>> ReadAsync(ICompanyStore store, Guid registrationId, CancellationToken ct)
    {
        var docs = await store.ListAsync<BusinessRegistrationDocument>(x => x.RegistrationId == registrationId, ct);
        var codes = docs.Select(x => x.DocumentType).ToArray();
        var types = (await store.ListAsync<RegistrationDocumentType>(x => codes.Contains(x.Code), ct)).ToDictionary(x => x.Code);
        return docs.OrderBy(x => x.UploadedAt).ThenBy(x => x.DocumentId).Select(x => {
            if (!types.TryGetValue(x.DocumentType, out var type)) throw new BusinessException(503, "DOCUMENT_TYPE_CATALOG_UNAVAILABLE");
            return new RegistrationDocumentView(x.DocumentId, x.DocumentType, type.Name, type.IsRequired, x.FileName, x.ContentType, x.UploadedAt);
        }).ToArray();
    }
}
