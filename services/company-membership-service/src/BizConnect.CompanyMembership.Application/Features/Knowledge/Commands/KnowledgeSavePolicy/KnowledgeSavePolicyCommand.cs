using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;
public sealed record KnowledgeSavePolicyCommand(Guid tenant, AiPolicyInput input) : IRequest<AiPolicyView>;
