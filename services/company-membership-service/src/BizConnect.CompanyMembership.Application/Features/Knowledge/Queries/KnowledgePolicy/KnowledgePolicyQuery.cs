using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy;
public sealed record KnowledgePolicyQuery(Guid tenant, Guid? company) : IRequest<AiPolicyView>;
