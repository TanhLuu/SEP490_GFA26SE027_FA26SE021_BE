using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistantAccount.Commands.AccountFactsRead;
public sealed record AccountFactsReadCommand(Guid tenant, Guid actor, AiAssistantOwnerScope scope) : IRequest<AiAssistantAccountSnapshot>;
