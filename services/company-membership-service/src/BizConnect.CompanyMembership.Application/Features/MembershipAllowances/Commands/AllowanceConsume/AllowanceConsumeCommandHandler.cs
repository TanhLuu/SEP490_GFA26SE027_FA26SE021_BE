using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceConsume;
public sealed class AllowanceConsumeCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null) : MembershipAllowanceContext(store, actor, clock, tenants, mediator, platformQuota, assistant), IRequestHandler<AllowanceConsumeCommand, AllowanceDecision>
{
    public Task<AllowanceDecision> Handle(AllowanceConsumeCommand request, CancellationToken ct)
    {
        var input = request.input;
        Validate(input);
        return store.SerializedAsync(input.TenantId, async () =>
        {
            await MembershipRules.TenantAsync(tenants, input.TenantId, ct);
            var operation = OperationKey(input.SourceService, input.IdempotencyKey);
            var attempts = await store.ListAsync<MembershipAllowanceUsage>(x => x.OperationKey == operation && x.ReleasesUsageId == null, ct);
            var previous = attempts.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.IdempotencyKey).FirstOrDefault();
            if (previous is not null)
            {
                Rules.Require(previous.TenantId == input.TenantId && previous.CompanyId == input.CompanyId && previous.BenefitCode == input.BenefitCode && previous.SourceReference == input.SourceReference && previous.RequestedQuantity == input.Quantity, 409, "BENEFIT_IDEMPOTENCY_CONFLICT");
                if (!previous.Allowed || await store.FindAsync<MembershipAllowanceUsage>(x => x.ReleasesUsageId == previous.Id, ct)is null)
                    return Decision(previous)with
                    {
                        Duplicate = true
                    };
            // A compensating release permits a retry reservation; ordinary replays never consume again.
            }

            var(member, term) = await ActiveAsync(input.TenantId, input.CompanyId, ct);
            var rule = PackageAllowances.Find(input.BenefitCode) ?? throw new BusinessException(400, "INVALID_PACKAGE_ALLOWANCE");
            Rules.Require(rule.SourceService == input.SourceService, 403, "BENEFIT_CALLER_FORBIDDEN");
            var version = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(503, "PACKAGE_VERSION_NOT_FOUND");
            var limit = rule.Limit(version);
            if (rule.Code == PackageAllowances.AiQuestions)
                limit = await EffectiveQuestionLimitAsync(input.TenantId, limit, ct);
            var included = limit != 0;
            var period = MembershipAllowanceFields.Period(rule, member, clock.GetUtcNow());
            var used = rule.Code == "AI_ASSISTANT_QUESTION" ? await MonthlyQuestionUsage.ReadAsync(store, input.TenantId, member.MembershipId, period.Start, period.End!.Value, ct) : (await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == member.MembershipId && x.BenefitCode == rule.Code && x.PeriodStart == period.Start, ct)).Sum(x => x.Quantity);
            Rules.Require(used >= 0, 503, "BENEFIT_USAGE_INVALID");
            var allowed = included && (limit is null || input.Quantity <= limit.Value - used);
            var after = allowed ? checked(used + input.Quantity) : used;
            var row = new MembershipAllowanceUsage
            {
                Id = Guid.NewGuid(),
                TenantId = input.TenantId,
                CompanyId = input.CompanyId,
                MembershipId = member.MembershipId,
                SubscriptionId = term.SubscriptionId,
                BenefitCode = rule.Code,
                PeriodStart = period.Start,
                PeriodEnd = period.End,
                Quantity = allowed ? input.Quantity : 0,
                RequestedQuantity = input.Quantity,
                SourceService = input.SourceService,
                SourceReference = input.SourceReference,
                OperationKey = operation,
                IdempotencyKey = operation + ":" + attempts.Count.ToString("D10"),
                Allowed = allowed,
                DenialCode = allowed ? null : included ? "MEMBERSHIP_BENEFIT_LIMIT_REACHED" : "MEMBERSHIP_BENEFIT_NOT_INCLUDED",
                LimitSnapshot = limit,
                UsedSnapshot = after,
                CreatedAt = clock.GetUtcNow()
            };
            store.Add(row);
            await store.SaveAsync(ct);
            return Decision(row);
        }, ct);
    }
}
