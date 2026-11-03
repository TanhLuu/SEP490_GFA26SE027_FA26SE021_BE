using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberViewDocument;
public sealed record MemberViewDocumentQuery(Guid tenant, Guid id, Guid documentId) : IRequest<DocumentDownload>;
