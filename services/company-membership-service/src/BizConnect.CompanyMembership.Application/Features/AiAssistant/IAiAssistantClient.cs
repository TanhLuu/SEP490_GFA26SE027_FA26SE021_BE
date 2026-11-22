using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
public interface IAiAssistantClient
{
    Task<int> MaxQuestionCharsAsync(Guid tenant, CancellationToken ct) => throw new BusinessException(503, "AI_USAGE_POLICY_NOT_CONFIGURED");
    Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation, AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiReadingProgressSink? onProgress = null);
}
