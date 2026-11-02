using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed record RegistrationDocumentView(Guid DocumentId, string DocumentType, string DocumentTypeName, bool IsRequired, string FileName, string ContentType, DateTimeOffset UploadedAt);
