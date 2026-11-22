using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy;
public sealed record KnowledgePolicyQuery(Guid tenant, Guid? company) : IRequest<AiPolicyView>;
