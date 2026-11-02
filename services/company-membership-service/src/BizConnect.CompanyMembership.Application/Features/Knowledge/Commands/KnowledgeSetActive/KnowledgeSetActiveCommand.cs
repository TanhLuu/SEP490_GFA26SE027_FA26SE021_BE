using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSetActive;
public sealed record KnowledgeSetActiveCommand(Guid tenant, Guid document, long version, bool active) : IRequest<AssociationKnowledgeDocument>;
