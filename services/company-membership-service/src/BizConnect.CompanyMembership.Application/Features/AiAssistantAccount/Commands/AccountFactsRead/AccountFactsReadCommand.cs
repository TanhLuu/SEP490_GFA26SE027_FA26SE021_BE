using MediatR;

using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.AiAssistantAccount;
namespace BizConnect.CompanyMembership.Application.Features.AiAssistantAccount.Commands.AccountFactsRead;
public sealed record AccountFactsReadCommand(Guid tenant, Guid actor, AiAssistantOwnerScope scope) : IRequest<AiAssistantAccountSnapshot>;
