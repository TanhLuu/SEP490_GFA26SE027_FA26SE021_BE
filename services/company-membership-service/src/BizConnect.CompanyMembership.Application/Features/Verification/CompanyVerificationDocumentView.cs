using BizConnect.CompanyMembership.Domain.Entities;

namespace BizConnect.CompanyMembership.Application.Features.Verification;

/// <summary>API shape of <see cref="CompanyVerificationDocument"/>: exactly the fields the entity serialized, so clients see no change.</summary>
public sealed record CompanyVerificationDocumentView(Guid DocumentId, Guid CaseId, string DocumentType, string FileName, string ObjectKey, string ContentType, string ChecksumSha256, DateTimeOffset UploadedAt)
{
    public static CompanyVerificationDocumentView From(CompanyVerificationDocument x) => new(x.DocumentId, x.CaseId, x.DocumentType, x.FileName, x.ObjectKey, x.ContentType, x.ChecksumSha256, x.UploadedAt);
}
