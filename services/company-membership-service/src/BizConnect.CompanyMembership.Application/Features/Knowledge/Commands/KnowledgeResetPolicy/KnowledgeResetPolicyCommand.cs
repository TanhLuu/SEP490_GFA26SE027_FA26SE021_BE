using System.ComponentModel.DataAnnotations;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Commands.KnowledgeResetPolicy;
public sealed record KnowledgeResetPolicyCommand(Guid tenant, long version) : IRequest<bool>;
