using BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public sealed class MembershipAllowanceActions(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly ITargetTenantValidation tenants = tenants;
    private readonly IPlatformMembershipQuota? platformQuota = platformQuota;
    private readonly IAiAssistantClient? assistant = assistant;
    private static readonly TimeSpan QuestionLimitWait = TimeSpan.FromSeconds(3);
    private Task<bool> AssistantEnabledAsync(Guid tenant, CancellationToken ct) => platformQuota is not null ? platformQuota.AiAssistantEnabledAsync(tenant, ct) : throw new BusinessException(503, "PLATFORM_QUOTA_UNAVAILABLE");

    public async Task<(Membership Member, MembershipPackageSubscription Term)> ActiveAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        await MembershipRules.TenantAsync(tenants, tenant, ct);
        var now = clock.GetUtcNow();
        Rules.Require(await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct)is not null, 403, "ACTIVE_COMPANY_REQUIRED");
        var member = await store.FindAsync<Membership>(x => x.TenantId == tenant && x.CompanyId == company && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now) && (x.EndsAt == null || x.EndsAt > now), ct) ?? throw new BusinessException(403, "MEMBERSHIP_NOT_ACTIVE");
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now, ct) ?? throw new BusinessException(403, "MEMBERSHIP_NOT_ACTIVE");
        return (member, term);
    }

    public static string OperationKey(string service, string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(service + "\n" + key))).ToLowerInvariant();
    public static AllowanceDecision Decision(MembershipAllowanceUsage row) => new(row.Allowed, row.LimitSnapshot, row.UsedSnapshot, row.LimitSnapshot is { } maximum ? Math.Max(0, maximum - row.UsedSnapshot) : null, row.PeriodEnd, row.DenialCode, ConsumptionId: row.Id);
    public static void Validate(AllowanceConsumeInput input)
    {
        Rules.Require(input.TenantId != Guid.Empty && input.CompanyId != Guid.Empty && input.Quantity > 0 && !string.IsNullOrWhiteSpace(input.BenefitCode) && input.BenefitCode.Length <= 80 && !string.IsNullOrWhiteSpace(input.IdempotencyKey) && input.IdempotencyKey.Length <= 128 && !string.IsNullOrWhiteSpace(input.SourceReference) && input.SourceReference.Length <= 200 && !string.IsNullOrWhiteSpace(input.SourceService) && input.SourceService.Length <= 100, 400, "INVALID_BENEFIT_REQUEST");
    }

    /// <summary>What a member holds open under a concurrent benefit; it stays open across package terms.</summary>
    public async Task<long> OpenUsageAsync(Membership member, PackageAllowanceRule rule, CancellationToken ct) =>
        (await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == member.MembershipId && x.BenefitCode == rule.Code && x.PeriodStart == member.CreatedAt, ct)).Sum(x => x.Quantity);

    /// <summary>Usage of the active package term, for allowance checks.</summary>
    public async Task<MembershipAllowancesView> AllowanceReadUsageAsync(Guid tenant, Guid company, CancellationToken ct){
        var(member, term) = await ActiveAsync(tenant, company, ct);
        var version = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(503, "PACKAGE_VERSION_NOT_FOUND");
        var entries = await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == member.MembershipId, ct);
        var assistantEnabled = await AssistantEnabledAsync(tenant, ct);
        var views = PackageAllowances.Rules.Select(rule =>
        {
            var limit = rule.Code == PackageAllowances.AiQuestions && !assistantEnabled ? 0 : rule.Limit(version);
            var period = MembershipAllowanceFields.Period(rule, member, term, clock.GetUtcNow());
            var matching = entries.Where(x => x.BenefitCode == rule.Code);
            var used = rule.IsConcurrent
                ? matching.Where(x => x.PeriodStart == period.Start).Sum(x => x.Quantity)
                : MonthlyAllowanceUsage.Count(matching.ToArray(), period.Start, period.End!.Value);
            return new MembershipAllowanceView(rule.FieldName, rule.Name, rule.Unit, limit, used, limit is { } maximum ? Math.Max(0, maximum - used) : null, period.End);
        }).ToArray();
        return new(tenant, company, member.MembershipId, term.SubscriptionId, views, assistant is not null && assistantEnabled && version.AiQuestionsPerMonth is not 0 ? await QuestionLimitAsync(assistant, tenant, ct) : null);
    }

    /// <summary>The benefits are this service's own data; only the question length belongs to AI. While AI is down or slow the
    /// length stays unknown (null) and the benefits are still shown. Asking a question checks the length again.</summary>
    private static async Task<int?> QuestionLimitAsync(IAiAssistantClient assistant, Guid tenant, CancellationToken ct)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limited.CancelAfter(QuestionLimitWait);
        try
        {
            return await assistant.MaxQuestionCharsAsync(tenant, limited.Token);
        }
        catch (BusinessException)
        {
            return null;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>Formerly the internal request AllowanceConsumeCommand.</summary>
    public Task<AllowanceDecision> AllowanceConsumeAsync(AllowanceConsumeInput input, CancellationToken ct){
        MembershipAllowanceActions.Validate(input);
        return store.SerializedAsync(input.TenantId, async () =>
        {
            await MembershipRules.TenantAsync(tenants, input.TenantId, ct);
            var operation = MembershipAllowanceActions.OperationKey(input.SourceService, input.IdempotencyKey);
            var attempts = await store.ListAsync<MembershipAllowanceUsage>(x => x.OperationKey == operation && x.ReleasesUsageId == null, ct);
            var previous = attempts.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.IdempotencyKey).FirstOrDefault();
            if (previous is not null)
            {
                Rules.Require(previous.TenantId == input.TenantId && previous.CompanyId == input.CompanyId && previous.BenefitCode == input.BenefitCode && previous.SourceReference == input.SourceReference && previous.RequestedQuantity == input.Quantity, 409, "BENEFIT_IDEMPOTENCY_CONFLICT");
                if (!previous.Allowed || await store.FindAsync<MembershipAllowanceUsage>(x => x.ReleasesUsageId == previous.Id, ct)is null)
                    return MembershipAllowanceActions.Decision(previous)with
                    {
                        Duplicate = true
                    };
            // A compensating release permits a retry reservation; ordinary replays never consume again.
            }

            var(member, term) = await ActiveAsync(input.TenantId, input.CompanyId, ct);
            var rule = PackageAllowances.Find(input.BenefitCode) ?? throw new BusinessException(400, "INVALID_PACKAGE_ALLOWANCE");
            Rules.Require(rule.SourceService == input.SourceService, 403, "BENEFIT_CALLER_FORBIDDEN");
            var version = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(503, "PACKAGE_VERSION_NOT_FOUND");
            var limit = rule.Code == PackageAllowances.AiQuestions && !await AssistantEnabledAsync(input.TenantId, ct) ? 0 : rule.Limit(version);
            var included = limit != 0;
            var period = MembershipAllowanceFields.Period(rule, member, term, clock.GetUtcNow());
            var used = rule.IsConcurrent
                ? await OpenUsageAsync(member, rule, ct)
                : await MonthlyAllowanceUsage.ReadAsync(store, input.TenantId, member.MembershipId,
                    period.Start, period.End!.Value, rule.Code, ct);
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
            return MembershipAllowanceActions.Decision(row);
        }, ct);
    }

    /// <summary>Formerly the internal request AllowanceReleaseCommand.</summary>
    public Task<AllowanceDecision> AllowanceReleaseAsync(AllowanceConsumeInput input, CancellationToken ct){
        MembershipAllowanceActions.Validate(input);
        return store.SerializedAsync(input.TenantId, async () =>
        {
            var operation = MembershipAllowanceActions.OperationKey(input.SourceService, input.IdempotencyKey);
            var previous = await store.FindAsync<MembershipAllowanceUsage>(x => x.OperationKey == operation && (x.ReleasesUsageId != null || x.IsReleaseTombstone), ct);
            if (previous is not null)
            {
                Rules.Require(previous.TenantId == input.TenantId && previous.CompanyId == input.CompanyId && previous.BenefitCode == input.BenefitCode && previous.SourceReference == input.SourceReference && previous.RequestedQuantity == input.Quantity, 409, "BENEFIT_IDEMPOTENCY_CONFLICT");
                return MembershipAllowanceActions.Decision(previous);
            }

            var rows = await store.ListAsync<MembershipAllowanceUsage>(x => x.TenantId == input.TenantId && x.CompanyId == input.CompanyId && x.BenefitCode == input.BenefitCode && x.SourceService == input.SourceService && x.SourceReference == input.SourceReference, ct);
            var released = rows.Where(x => x.ReleasesUsageId != null).Select(x => x.ReleasesUsageId).ToHashSet();
            var origin = rows.Where(x => x.Quantity > 0 && !released.Contains(x.Id) && (input.ConsumptionId == null || x.Id == input.ConsumptionId)).OrderByDescending(x => x.CreatedAt).FirstOrDefault();
            if (origin is null)
            {
                var old = rows.Where(x => x.ReleasesUsageId != null || x.IsReleaseTombstone).OrderByDescending(x => x.CreatedAt).FirstOrDefault();
                if (old is not null)
                    return MembershipAllowanceActions.Decision(old);
                var rule = PackageAllowances.Find(input.BenefitCode) ?? throw new BusinessException(400, "INVALID_PACKAGE_ALLOWANCE");
                Rules.Require(rule.SourceService == input.SourceService, 403, "BENEFIT_CALLER_FORBIDDEN");
                if (!rule.IsConcurrent)
                    return new(true, null, 0, null, null);
                var member = await store.FindAsync<Membership>(x => x.TenantId == input.TenantId && x.CompanyId == input.CompanyId, ct);
                var terms = member is null ? [] : await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PAID, ct);
                var term = terms.OrderByDescending(x => x.StartsAt).FirstOrDefault();
                if (member is null || term is null)
                    return new(true, null, 0, null, null);
                // A resource closed before initial reconciliation cannot be resurrected by a stale source snapshot.
                var tombstone = new MembershipAllowanceUsage
                {
                    Id = Guid.NewGuid(),
                    TenantId = input.TenantId,
                    CompanyId = input.CompanyId,
                    MembershipId = member.MembershipId,
                    SubscriptionId = term.SubscriptionId,
                    BenefitCode = input.BenefitCode,
                    PeriodStart = member.CreatedAt,
                    RequestedQuantity = input.Quantity,
                    SourceService = input.SourceService,
                    SourceReference = input.SourceReference,
                    OperationKey = operation,
                    IdempotencyKey = operation + ":retired",
                    Allowed = true,
                    IsReleaseTombstone = true,
                    CreatedAt = clock.GetUtcNow()
                };
                store.Add(tombstone);
                await store.SaveAsync(ct);
                return MembershipAllowanceActions.Decision(tombstone);
            }

            Rules.Require(input.Quantity == origin.Quantity, 400, "BENEFIT_RELEASE_QUANTITY_MISMATCH");
            var used = (await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == origin.MembershipId && x.BenefitCode == origin.BenefitCode && x.PeriodStart == origin.PeriodStart, ct)).Sum(x => x.Quantity) - origin.Quantity;
            Rules.Require(used >= 0, 503, "BENEFIT_USAGE_INVALID");
            var release = new MembershipAllowanceUsage
            {
                Id = Guid.NewGuid(),
                TenantId = origin.TenantId,
                CompanyId = origin.CompanyId,
                MembershipId = origin.MembershipId,
                SubscriptionId = origin.SubscriptionId,
                BenefitCode = origin.BenefitCode,
                PeriodStart = origin.PeriodStart,
                PeriodEnd = origin.PeriodEnd,
                Quantity = -origin.Quantity,
                RequestedQuantity = input.Quantity,
                SourceService = origin.SourceService,
                SourceReference = origin.SourceReference,
                ReleasesUsageId = origin.Id,
                OperationKey = operation,
                IdempotencyKey = origin.Id.ToString("N") + ":release",
                Allowed = true,
                LimitSnapshot = origin.LimitSnapshot,
                UsedSnapshot = used,
                CreatedAt = clock.GetUtcNow()
            };
            store.Add(release);
            await store.SaveAsync(ct);
            return MembershipAllowanceActions.Decision(release);
        }, ct);
    }
}
