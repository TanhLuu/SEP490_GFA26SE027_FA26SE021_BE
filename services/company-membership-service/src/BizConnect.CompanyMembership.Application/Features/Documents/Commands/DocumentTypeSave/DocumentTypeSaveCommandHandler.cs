using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Verification.Commands.EnforceRequiredDocuments;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Commands.DocumentTypeSave;
public sealed class DocumentTypeSaveCommandHandler(DocumentTypeCatalogActions actions, ICompanyDataStore store, IBusinessActor actor, RequiredDocumentEnforcementSignal? enforcement = null) : IRequestHandler<DocumentTypeSaveCommand, RegistrationDocumentTypeView>
{
    public async Task<RegistrationDocumentTypeView> Handle(DocumentTypeSaveCommand request, CancellationToken ct)
    {
        var r = await HandleCoreAsync(request, ct);
        // Making a type required, or no longer required, reaches companies right away; associations are checked by
        // Platform & Tenant.
        enforcement?.Wake();
        return RegistrationDocumentTypeView.From(r);
    }

    private async Task<RegistrationDocumentType> HandleCoreAsync(DocumentTypeSaveCommand request, CancellationToken ct)
    {
        var id = request.id;
        var input = request.input;
        await actor.SuperAdminAsync(ct);
        var name = input.Name.Trim();
        var description = input.Description?.Trim();
        Rules.Require(name.Length is >= 1 and <= 200 && !name.Any(char.IsControl) && (description?.Length ?? 0) <= 500, 400, "INVALID_DOCUMENT_TYPE");
        Rules.Require(input.Status is { } status && Enum.IsDefined(status), 400, "INVALID_STATUS");
        return await store.SerializedAsync(DocumentTypeCatalogActions.LockId, async () =>
        {
            var item = id is { } existing ? await actions.FindAsync(existing, ct) : new RegistrationDocumentType
            {
                DocumentTypeId = Guid.NewGuid()
            };
            if (id is not null)
                Rules.Version(item.Version, input.Version);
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
            // Stopping a type, or hiding it from businesses, would leave a company unable to answer a request for it.
            if (id is not null && item.Status == ActiveStatus.ACTIVE && item.ForBusiness && (input.Status != ActiveStatus.ACTIVE || !forBusiness))
                Rules.Require(await DocumentTypeCatalogActions.OpenRequestsAsync(store, item.Code, ct) == 0, 409, "DOCUMENT_TYPE_REQUESTED");
            // Counted under the catalog lock, so two administrators cannot both add the last one. A side already above the
            // limit keeps working; only making another type mandatory for it is refused.
            if (required && !item.IsRequired)
                Rules.Require((await store.ListAsync<RegistrationDocumentType>(x => x.DocumentTypeId != item.DocumentTypeId && x.Status == ActiveStatus.ACTIVE && x.IsRequired && x.ForBusiness, ct)).Count < CompanyVerificationRules.MaximumRequestedTypes, 409, "MANDATORY_DOCUMENT_TYPE_LIMIT");
            if (requiredForAssociation && !item.RequiredForAssociation)
                Rules.Require((await store.ListAsync<RegistrationDocumentType>(x => x.DocumentTypeId != item.DocumentTypeId && x.Status == ActiveStatus.ACTIVE && x.RequiredForAssociation && x.ForAssociation, ct)).Count < CompanyVerificationRules.MaximumRequestedTypes, 409, "MANDATORY_DOCUMENT_TYPE_LIMIT");
            if (id is null)
            {
                item.Code = "DOC_" + item.DocumentTypeId.ToString("N").ToUpperInvariant();
                store.Add(item);
            }

            item.Name = name;
            item.Description = string.IsNullOrEmpty(description) ? null : description;
            item.Status = input.Status!.Value;
            item.IsRequired = required;
            item.ForBusiness = forBusiness;
            item.ForAssociation = forAssociation;
            item.RequiredForAssociation = requiredForAssociation;
            if (id is not null)
                store.Touch(item);
            await store.SaveAsync(ct);
            return item;
        }, ct);
    }
}
