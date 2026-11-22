using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Documents.Queries.DownloadRegistrationDocument;
public sealed record DownloadRegistrationDocumentQuery(Guid Id, Guid DocumentId, bool Admin) : IRequest<DocumentDownload>;
