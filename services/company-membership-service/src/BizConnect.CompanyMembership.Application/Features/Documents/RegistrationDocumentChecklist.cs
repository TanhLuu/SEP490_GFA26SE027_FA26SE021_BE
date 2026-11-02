using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Documents;
public sealed record RegistrationDocumentChecklist(IReadOnlyList<RegistrationDocumentType> Types, IReadOnlyList<DocumentTypeRequirement> MissingTypes, bool IsComplete);
