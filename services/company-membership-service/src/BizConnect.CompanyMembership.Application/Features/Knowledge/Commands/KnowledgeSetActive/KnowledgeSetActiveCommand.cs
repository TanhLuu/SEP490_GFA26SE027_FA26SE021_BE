using BizConnect.CompanyMembership.Application.Features.Knowledge;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive;
public sealed record KnowledgeSetActiveCommand(Guid tenant, Guid document, long version, bool active) : IRequest<KnowledgeDocumentView>;
