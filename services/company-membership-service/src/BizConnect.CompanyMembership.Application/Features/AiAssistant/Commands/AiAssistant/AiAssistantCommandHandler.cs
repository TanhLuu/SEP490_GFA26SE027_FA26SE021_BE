using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.AiAssistant.Commands.AiAssistant;
public sealed class AiAssistantCommandHandler(IBusinessActor actor, ICompanyDataStore store, IAiAssistantClient client, TimeProvider? time = null, MediatR.ISender? benefits = null) : IRequestHandler<AiAssistantCommand, object>
{
    public async Task<object> Handle(AiAssistantCommand command, CancellationToken ct)
    {
        Rules.Require(command.TenantId != Guid.Empty, 400, "INVALID_TENANT_ID");
        Rules.Require(command.CompanyId != Guid.Empty, 400, "INVALID_COMPANY_ID");
        var company = command.CompanyId;
        await actor.OwnerAsync(company, ct);
        Rules.Require(await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct)is not null, 403, "ACTIVE_COMPANY_REQUIRED");
        var now = (time ?? TimeProvider.System).GetUtcNow();
        Rules.Require(await store.FindAsync<Membership>(x => x.CompanyId == company && x.TenantId == command.TenantId && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now) && (x.EndsAt == null || x.EndsAt > now), ct)is not null, 403, "ACTIVE_MEMBERSHIP_REQUIRED");
        if (command.Operation != AiAssistantOperation.Create)
            Rules.Require(command.ConversationId is { } id && id != Guid.Empty, 400, "AI_CONVERSATION_REQUIRED");
        if (command.Operation == AiAssistantOperation.Answer)
            Rules.Require(command.Input is { ClientRequestId: var requestId, Message: var message } && requestId != Guid.Empty && !string.IsNullOrWhiteSpace(message), 400, "AI_INVALID_REQUEST");
        AllowanceConsumeInput? reservation = null;
        AllowanceDecision? decision = null;
        if (command.Operation == AiAssistantOperation.Answer)
        {
            var maximum = await client.MaxQuestionCharsAsync(command.TenantId, ct);
            if (command.Input!.Message.Length > maximum)
                throw new BusinessException(422, "AI_QUESTION_TOO_LONG", maximum);
            Rules.Require(benefits is not null, 503, "MEMBERSHIP_BENEFIT_NOT_CONFIGURED");
            var reference = $"assistant:{actor.AccountId:D}:{command.Input!.ClientRequestId:D}";
            reservation = new(command.TenantId, company, "AI_ASSISTANT_QUESTION", 1, reference, "company-membership-service", reference);
            decision = await benefits!.Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume.AllowanceConsumeCommand(reservation), ct);
            Rules.Require(decision.Allowed, 403, decision.Code ?? "MEMBERSHIP_BENEFIT_LIMIT_REACHED");
            reservation = reservation with
            {
                ConsumptionId = decision.ConsumptionId
            };
        }

        try
        {
            var answer = await client.SendAsync(command.Operation, command.TenantId, actor.AccountId, command.ConversationId, command.Input, ct, command.Operation == AiAssistantOperation.Answer ? command.OnDelta : null, command.Operation == AiAssistantOperation.Answer ? new AiAssistantOwnerScope(company) : null);
            if (reservation is not null && answer is AiAnswerView result && (result.Status is "FAILED" or "CANCELLED" || result.NoEvidence))
                await benefits!.Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease.AllowanceReleaseCommand(reservation!with { IdempotencyKey = "release:" + decision!.ConsumptionId!.Value.ToString("N") }), CancellationToken.None);
            return answer;
        }
        catch
        {
            // A failed replay must never compensate a previously successful answer.
            if (reservation is not null && decision is { Duplicate: false })
                await benefits!.Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease.AllowanceReleaseCommand(reservation with { IdempotencyKey = "release:" + decision!.ConsumptionId!.Value.ToString("N") }), CancellationToken.None);
            throw;
        }
    }
}
