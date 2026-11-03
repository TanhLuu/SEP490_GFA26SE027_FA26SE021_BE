using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListChangeDocumentTypes;
public sealed record ListChangeDocumentTypesQuery(Guid CompanyId) : IRequest<IReadOnlyList<DocumentTypeRequirement>>;
