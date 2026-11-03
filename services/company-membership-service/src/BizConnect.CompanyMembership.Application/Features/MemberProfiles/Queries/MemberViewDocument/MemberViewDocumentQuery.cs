using MediatR;

using BizConnect.CompanyMembership.Application.Features.Documents;
namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument;
public sealed record MemberViewDocumentQuery(Guid tenant, Guid id, Guid documentId) : IRequest<DocumentDownload>;
