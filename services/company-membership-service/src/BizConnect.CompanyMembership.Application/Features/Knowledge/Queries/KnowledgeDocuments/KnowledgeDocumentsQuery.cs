using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments;
public sealed record KnowledgeDocumentsQuery(Guid tenant) : IRequest<IReadOnlyList<KnowledgeDocumentView>>;
