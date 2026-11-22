using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed record VerificationDocumentView(Guid DocumentId, string DocumentType, string DocumentTypeName, string FileName, string ContentType, DateTimeOffset UploadedAt, bool Submitted);
