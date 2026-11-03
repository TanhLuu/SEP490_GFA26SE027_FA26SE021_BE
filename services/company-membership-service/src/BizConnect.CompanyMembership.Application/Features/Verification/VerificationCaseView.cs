using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed record VerificationCaseView(CompanyVerificationCase Case, VerifiedValues Current, bool Overdue, IReadOnlyList<VerificationDocumentView> Documents, IReadOnlyList<CompanyVerificationHistory> History, IReadOnlyList<DocumentTypeRequirement> RequestedDocuments, IReadOnlyList<DocumentTypeRequirement> UploadableDocuments);
