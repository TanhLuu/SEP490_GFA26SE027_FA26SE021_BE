using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListChangeDocumentTypes;
public sealed record ListChangeDocumentTypesQuery(Guid CompanyId) : IRequest<IReadOnlyList<DocumentTypeRequirement>>;
