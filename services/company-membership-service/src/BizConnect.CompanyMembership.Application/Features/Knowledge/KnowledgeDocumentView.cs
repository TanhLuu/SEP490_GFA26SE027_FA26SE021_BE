using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge;
public sealed record KnowledgeDocumentView(Guid DocumentId, Guid TenantId, string Title, string OriginalFileName, string? DetectedFileType, int CharacterCount, int? PageCount, int SourceVersion, KnowledgeDocumentStatus Status, string? FailureCode, Guid UploadedBy, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, long Version, bool HasOriginalFile)
{
    public static KnowledgeDocumentView From(AssociationKnowledgeDocument x) => new(x.DocumentId, x.TenantId, x.Title, x.OriginalFileName, x.DetectedFileType, x.CharacterCount, x.PageCount, x.SourceVersion, x.Status, x.FailureCode, x.UploadedBy, x.CreatedAt, x.UpdatedAt, x.Version, x.HasOriginalFile());
}
