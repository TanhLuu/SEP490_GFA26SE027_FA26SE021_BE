using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public interface IAiKnowledgeClient
{
    Task<KnowledgeIngestResult> UploadAsync(Guid tenant, Guid document, int version, string title, string filename, string contentType, Stream stream, CancellationToken ct);
    Task SetActiveAsync(Guid tenant, Guid document, int sourceVersion, bool active, CancellationToken ct);
    /// <summary>Removes every version of the document, with its passages and vectors, from AI. Idempotent.</summary>
    Task PurgeAsync(Guid tenant, Guid document, CancellationToken ct);
    Task<string> PreviewAsync(Guid tenant, Guid document, int version, string title, string filename, Stream stream, CancellationToken ct);
}
