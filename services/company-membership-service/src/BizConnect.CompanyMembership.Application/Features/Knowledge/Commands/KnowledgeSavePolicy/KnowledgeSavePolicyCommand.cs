using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeSavePolicy;
public sealed record KnowledgeSavePolicyCommand(Guid tenant, AiPolicyInput input) : IRequest<AiPolicyView>;
