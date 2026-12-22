using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListCompanyDocuments;
public sealed class ListCompanyDocumentsQueryHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<ListCompanyDocumentsQuery, CompanyDocumentsView>
{
    public async Task<CompanyDocumentsView> Handle(ListCompanyDocumentsQuery request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        await actor.OwnerAsync(companyId, ct);
        var company = await actions.CompanyAsync(companyId, ct);
        var types = await store.ListAsync<RegistrationDocumentType>(x => x.Status == ActiveStatus.ACTIVE && x.ForBusiness, ct);
        var approved = await ApprovedAsync(companyId, ct);
        var open = await actions.OpenCaseAsync(companyId, VerificationCaseKind.REVERIFICATION, ct);
        var openTypes = open is null ? [] : (await store.ListAsync<CompanyVerificationDocument>(x => x.CaseId == open.CaseId && x.RemovedAt == null, ct)).Select(x => x.DocumentType).ToHashSet(StringComparer.Ordinal);
        // The owner's own dossier still being prepared takes more files; any other open one has to end first.
        var own = open is { Status: VerificationCaseStatus.AWAITING_OWNER } && await actions.SelfSubmittedAsync(open, ct);
        var blocked = await actions.SelfSubmissionBlockAsync(company, ct)
            ?? (open is null ? null : !own ? "VERIFICATION_CASE_ALREADY_OPEN" : CompanyVerificationRules.Overdue(open, clock.GetUtcNow()) ? "VERIFICATION_REQUEST_EXPIRED" : null);
        DocumentProgress? Progress(string code) => open is null ? null
            : openTypes.Contains(code) ? open.Status == VerificationCaseStatus.SUBMITTED ? DocumentProgress.IN_REVIEW : open.SubmittedAt is null ? DocumentProgress.DRAFT : DocumentProgress.NEEDS_MORE
            : !own && open.Status == VerificationCaseStatus.AWAITING_OWNER && open.RequestedDocumentTypes.Contains(code, StringComparer.Ordinal) ? DocumentProgress.REQUESTED : null;
        return new(blocked, own && blocked is null ? open!.CaseId : null, types.OrderByDescending(x => x.IsRequired).ThenBy(x => x.Name, StringComparer.Ordinal).Select(type =>
        {
            var current = approved[type.Code].OrderByDescending(x => x.At).FirstOrDefault();
            return new CompanyDocumentItem(type.Code, type.Name, type.Description, type.IsRequired, current?.At, current?.Files ?? [], Progress(type.Code), blocked is null && !type.IsRequired);
        }).ToArray());
    }

    private sealed record Version(string Type, DateTimeOffset At, IReadOnlyList<CompanyDocumentFile> Files);

    /// <summary>The files of each type in each approved dossier (the registration, then every approved case).</summary>
    private async Task<ILookup<string, Version>> ApprovedAsync(Guid companyId, CancellationToken ct)
    {
        var registrations = (await store.ListAsync<BusinessRegistration>(x => x.CompanyId == companyId && x.Status == BusinessRegistrationStatus.APPROVED, ct)).ToDictionary(x => x.RegistrationId, x => x.ReviewedAt ?? x.UpdatedAt);
        var registrationIds = registrations.Keys.ToArray();
        var cases = (await store.ListAsync<CompanyVerificationCase>(x => x.CompanyId == companyId && x.Status == VerificationCaseStatus.APPROVED, ct)).ToDictionary(x => x.CaseId, x => x.DecidedAt ?? x.UpdatedAt);
        var caseIds = cases.Keys.ToArray();
        var fromRegistration = (await store.ListAsync<BusinessRegistrationDocument>(x => registrationIds.Contains(x.RegistrationId) && x.RemovedAt == null, ct))
            .GroupBy(x => (x.RegistrationId, x.DocumentType)).Select(g => new Version(g.Key.DocumentType, registrations[g.Key.RegistrationId], g.OrderBy(x => x.UploadedAt).Select(x => new CompanyDocumentFile(x.RegistrationId, null, x.DocumentId, x.FileName, x.ContentType, x.UploadedAt)).ToArray()));
        var fromCases = (await store.ListAsync<CompanyVerificationDocument>(x => caseIds.Contains(x.CaseId) && x.RemovedAt == null, ct))
            .GroupBy(x => (x.CaseId, x.DocumentType)).Select(g => new Version(g.Key.DocumentType, cases[g.Key.CaseId], g.OrderBy(x => x.UploadedAt).Select(x => new CompanyDocumentFile(null, x.CaseId, x.DocumentId, x.FileName, x.ContentType, x.UploadedAt)).ToArray()));
        return fromRegistration.Concat(fromCases).ToLookup(x => x.Type, StringComparer.Ordinal);
    }
}
