using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.DownloadVerificationDocument;
public sealed record DownloadVerificationDocumentQuery(Guid CaseId, Guid DocumentId, Guid? OwnerCompanyId) : IRequest<DocumentDownload>;
