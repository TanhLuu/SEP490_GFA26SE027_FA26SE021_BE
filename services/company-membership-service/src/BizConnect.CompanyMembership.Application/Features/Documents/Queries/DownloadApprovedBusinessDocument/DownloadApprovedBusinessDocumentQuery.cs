using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadApprovedBusinessDocument;
public sealed record DownloadApprovedBusinessDocumentQuery(Guid Id, Guid DocumentId, Guid? TenantId) : IRequest<DocumentDownload>;
