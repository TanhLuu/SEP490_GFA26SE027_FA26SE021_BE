using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument;
public sealed record DownloadApprovedBusinessDocumentQuery(Guid Id, Guid DocumentId, Guid? TenantId) : IRequest<DocumentDownload>;
