using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed record RegistrationDocumentView(Guid DocumentId, string DocumentType, string DocumentTypeName, bool IsRequired, string FileName, string ContentType, DateTimeOffset UploadedAt);
