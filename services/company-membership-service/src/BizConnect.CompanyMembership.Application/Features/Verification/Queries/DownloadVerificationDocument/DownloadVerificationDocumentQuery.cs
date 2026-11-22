using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.DownloadVerificationDocument;
public sealed record DownloadVerificationDocumentQuery(Guid CaseId, Guid DocumentId, Guid? OwnerCompanyId) : IRequest<DocumentDownload>;
