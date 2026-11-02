using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
public interface IAiAssistantClient
{
    Task<int> MaxQuestionCharsAsync(Guid tenant, CancellationToken ct) => throw new BusinessException(503, "AI_USAGE_POLICY_NOT_CONFIGURED");
    Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation, AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiAssistantOwnerScope? ownerScope = null);
}
