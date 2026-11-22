namespace BizConnect.CompanyMembership.Application.Features.AiAssistant;
public enum AiAssistantOperation
{
    Create,
    Answer,
    Deactivate
}

public delegate Task AiAnswerDeltaSink(string text, CancellationToken ct);
