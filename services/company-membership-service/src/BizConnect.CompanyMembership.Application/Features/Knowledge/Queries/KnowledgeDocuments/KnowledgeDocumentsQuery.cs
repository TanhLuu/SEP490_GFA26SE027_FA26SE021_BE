using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeDocuments;
public sealed record KnowledgeDocumentsQuery(Guid tenant) : IRequest<IReadOnlyList<KnowledgeDocumentView>>;
