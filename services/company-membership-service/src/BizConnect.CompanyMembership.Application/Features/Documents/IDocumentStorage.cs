using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
public interface IDocumentStorage
{
    Task<StoredDocument> PutAsync(string kind, Guid id, Stream content, string contentType, CancellationToken ct);
    Task<DocumentDownload> ReadAsync(string kind, Guid id, string key, string checksum, string fileName, CancellationToken ct);
    Task DeleteAsync(string kind, Guid id, string key, CancellationToken ct);
}
