using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed record AiAssistantInput(
    [Required, MinLength(1)] string Message,
    [Required] Guid ClientRequestId);
public sealed record AiConversationView(Guid ConversationId, bool IsActive, DateTimeOffset? ExpiresAt = null);
public sealed record AiCitationView(string SourceType, string ExternalSourceId, string ExternalDocumentId,
    string? Title, string Excerpt, double Score, string SourceVersion);
public sealed record AiAnswerView(Guid? ExecutionId, string Status, string? Content, bool Duplicate,
    int? RetrievedChunkCount,
    IReadOnlyList<AiCitationView>? Citations = null, string? Disclaimer = null, bool NoEvidence = false);
public enum AiAssistantOperation { Create, Answer, Deactivate }
// Internal only. Created AFTER OwnerAsync and active membership checks, never HTTP input.
public sealed record AiAssistantOwnerScope(Guid CompanyId);
/// <summary>Receives validated answer text from AI. The returned final answer remains authoritative.</summary>
public delegate Task AiAnswerDeltaSink(string text, CancellationToken ct);
public interface IAiAssistantClient
{
    Task<int> MaxQuestionCharsAsync(Guid tenant, CancellationToken ct) => throw new BusinessException(503, "AI_USAGE_POLICY_NOT_CONFIGURED");
    Task<object> SendAsync(AiAssistantOperation operation, Guid tenant, Guid actor, Guid? conversation,
        AiAssistantInput? input, CancellationToken ct, AiAnswerDeltaSink? onDelta = null, AiAssistantOwnerScope? ownerScope = null);
}
public sealed record AiAssistantCommand(AiAssistantOperation Operation, Guid TenantId, Guid CompanyId,
    Guid? ConversationId, AiAssistantInput? Input, AiAnswerDeltaSink? OnDelta = null) : IRequest<object>;

public sealed class AiAssistantHandler(IBusinessActor actor, ICompanyStore store, IAiAssistantClient client, TimeProvider? time = null, MembershipAllowanceService? benefits = null)
    : IRequestHandler<AiAssistantCommand, object>
{
    public async Task<object> Handle(AiAssistantCommand command, CancellationToken ct)
    {
        Rules.Require(command.TenantId != Guid.Empty, 400, "INVALID_TENANT_ID");
        Rules.Require(command.CompanyId != Guid.Empty, 400, "INVALID_COMPANY_ID");
        var company = command.CompanyId;
        await actor.OwnerAsync(company, ct);
        Rules.Require(await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct) is not null,
            403, "ACTIVE_COMPANY_REQUIRED");
        var now = (time ?? TimeProvider.System).GetUtcNow();
        Rules.Require(await store.FindAsync<Membership>(x => x.CompanyId == company && x.TenantId == command.TenantId && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now) && (x.EndsAt == null || x.EndsAt > now), ct) is not null,
            403, "ACTIVE_MEMBERSHIP_REQUIRED");
        if (command.Operation != AiAssistantOperation.Create)
            Rules.Require(command.ConversationId is { } id && id != Guid.Empty, 400, "AI_CONVERSATION_REQUIRED");
        if (command.Operation == AiAssistantOperation.Answer)
            Rules.Require(command.Input is { ClientRequestId: var requestId, Message: var message }
                && requestId != Guid.Empty && !string.IsNullOrWhiteSpace(message),
                400, "AI_INVALID_REQUEST");
        AllowanceConsumeInput? reservation = null;
        AllowanceDecision? decision = null;
        if (command.Operation == AiAssistantOperation.Answer)
        {
            var maximum = await client.MaxQuestionCharsAsync(command.TenantId, ct);
            if (command.Input!.Message.Length > maximum) throw new BusinessException(422, "AI_QUESTION_TOO_LONG", maximum);
            Rules.Require(benefits is not null, 503, "MEMBERSHIP_BENEFIT_NOT_CONFIGURED");
            var reference = $"assistant:{actor.AccountId:D}:{command.Input!.ClientRequestId:D}";
            reservation = new(command.TenantId, company, "AI_ASSISTANT_QUESTION", 1, reference,
                "company-membership-service", reference);
            decision = await benefits!.ConsumeAsync(reservation, ct);
            Rules.Require(decision.Allowed, 403, decision.Code ?? "MEMBERSHIP_BENEFIT_LIMIT_REACHED");
            reservation = reservation with { ConsumptionId = decision.ConsumptionId };
        }
        try
        {
            var answer = await client.SendAsync(command.Operation, command.TenantId, actor.AccountId,
                command.ConversationId, command.Input, ct, command.Operation == AiAssistantOperation.Answer ? command.OnDelta : null,
                command.Operation == AiAssistantOperation.Answer ? new AiAssistantOwnerScope(company) : null);
            if (reservation is not null && answer is AiAnswerView result && (result.Status is "FAILED" or "CANCELLED" || result.NoEvidence))
                await benefits!.ReleaseAsync(reservation! with { IdempotencyKey = "release:" + decision!.ConsumptionId!.Value.ToString("N") }, CancellationToken.None);
            return answer;
        }
        catch
        {
            // A failed replay must never compensate a previously successful answer.
            if (reservation is not null && decision is { Duplicate: false })
                await benefits!.ReleaseAsync(reservation with { IdempotencyKey = "release:" + decision!.ConsumptionId!.Value.ToString("N") }, CancellationToken.None);
            throw;
        }
    }
}
