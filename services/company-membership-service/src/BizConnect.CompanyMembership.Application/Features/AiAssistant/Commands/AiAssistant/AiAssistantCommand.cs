using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant;
public sealed record AiAssistantCommand(AiAssistantOperation Operation, Guid TenantId, Guid CompanyId, Guid? ConversationId, AiAssistantInput? Input, AiAnswerDeltaSink? OnDelta = null) : IRequest<object>;
