using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Verification;
/// <param name="SelfSubmitted">The owner opened it to add optional documents: it never suspends and only the owner cancels it.</param>
/// <param name="Consequences">Platform view of an open case: what each decision would do now.</param>
public sealed record VerificationCaseView(CompanyVerificationCase Case, VerifiedValues Current, bool Overdue, IReadOnlyList<VerificationDocumentView> Documents, IReadOnlyList<CompanyVerificationHistory> History, IReadOnlyList<DocumentTypeRequirement> RequestedDocuments, IReadOnlyList<DocumentTypeRequirement> UploadableDocuments, bool SelfSubmitted = false, VerificationConsequences? Consequences = null);
