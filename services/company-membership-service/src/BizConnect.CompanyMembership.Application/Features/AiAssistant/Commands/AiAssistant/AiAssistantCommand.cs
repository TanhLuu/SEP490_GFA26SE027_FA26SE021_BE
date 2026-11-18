using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.AiAssistant;
namespace BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant;
public sealed record AiAssistantCommand(AiAssistantOperation Operation, Guid TenantId, Guid CompanyId, Guid? ConversationId, AiAssistantInput? Input, AiAnswerDeltaSink? OnDelta = null, AiReadingProgressSink? OnProgress = null) : IRequest<object>;
