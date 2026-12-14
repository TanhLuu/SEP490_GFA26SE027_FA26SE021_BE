using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
/// <summary>RemovedAt is populated only for historical evidence shown to a platform reviewer.</summary>
public sealed record RegistrationDocumentView(Guid DocumentId, string DocumentType, string DocumentTypeName, bool IsRequired, string FileName, string ContentType, DateTimeOffset UploadedAt, bool Submitted = false, DateTimeOffset? RemovedAt = null);
