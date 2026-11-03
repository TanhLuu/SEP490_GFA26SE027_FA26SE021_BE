using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification;
public sealed record VerificationDocumentView(Guid DocumentId, string DocumentType, string DocumentTypeName, string FileName, string ContentType, DateTimeOffset UploadedAt, bool Submitted);
