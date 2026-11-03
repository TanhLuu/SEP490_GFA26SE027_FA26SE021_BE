using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed record VerificationCaseView(CompanyVerificationCase Case, VerifiedValues Current, bool Overdue, IReadOnlyList<VerificationDocumentView> Documents, IReadOnlyList<CompanyVerificationHistory> History, IReadOnlyList<DocumentTypeRequirement> RequestedDocuments, IReadOnlyList<DocumentTypeRequirement> UploadableDocuments);
