using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
/// <param name="RemovedAt">Set only in the platform view, for a reviewed file the owner later removed.</param>
public sealed record VerificationDocumentView(Guid DocumentId, string DocumentType, string DocumentTypeName, string FileName, string ContentType, DateTimeOffset UploadedAt, bool Submitted, DateTimeOffset? RemovedAt = null);
