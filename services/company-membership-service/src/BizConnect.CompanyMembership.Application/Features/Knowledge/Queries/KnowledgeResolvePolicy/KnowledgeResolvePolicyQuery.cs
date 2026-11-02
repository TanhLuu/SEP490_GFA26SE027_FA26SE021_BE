using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgeResolvePolicy;
public sealed record KnowledgeResolvePolicyQuery(Guid? tenant) : IRequest<AiPolicyView>;
