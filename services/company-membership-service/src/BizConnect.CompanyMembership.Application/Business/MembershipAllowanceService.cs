using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipAllowanceService(ICompanyStore store, IBusinessActor actor, TimeProvider clock,
    ITargetTenantValidation tenants, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null)
{
    public async Task<IReadOnlyList<AllowanceField>> FieldsAsync(CancellationToken ct)
    {
        await actor.ApplicantAsync(ct);
        return MembershipAllowanceFields.All;
    }
    public async Task<long> QuestionLimitAsync(Guid tenant, CancellationToken ct) =>
        platformQuota is not null ? await platformQuota.AiQuestionsAsync(tenant, ct)
            : throw new BusinessException(503, "PLATFORM_QUOTA_UNAVAILABLE");

    public async Task<long> AssociationQuestionLimitAsync(Guid tenant, CancellationToken ct)
    {
        await actor.AssociationAsync(tenant, ct);
        return await QuestionLimitAsync(tenant, ct);
    }

    private async Task<long> EffectiveQuestionLimitAsync(Guid tenant, long? packageLimit, CancellationToken ct)
    {
        var ceiling = await QuestionLimitAsync(tenant, ct);
        return Math.Min(packageLimit ?? ceiling, ceiling);
    }

    private async Task<(Membership Member, MembershipPackageSubscription Term)> ActiveAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        await MembershipRules.TenantAsync(tenants, tenant, ct);
        var now = clock.GetUtcNow();
        Rules.Require(await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct) is not null,
            403, "ACTIVE_COMPANY_REQUIRED");
        var member = await store.FindAsync<Membership>(x => x.TenantId == tenant && x.CompanyId == company
            && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now)
            && (x.EndsAt == null || x.EndsAt > now), ct) ?? throw new BusinessException(403, "MEMBERSHIP_NOT_ACTIVE");
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId
            && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now, ct)
            ?? throw new BusinessException(403, "MEMBERSHIP_NOT_ACTIVE");
        return (member, term);
    }
    private static string OperationKey(string service, string key) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(service + "\n" + key))).ToLowerInvariant();
    private static AllowanceDecision Decision(MembershipAllowanceUsage row) =>
        new(row.Allowed, row.LimitSnapshot, row.UsedSnapshot, row.LimitSnapshot is { } maximum ? Math.Max(0, maximum - row.UsedSnapshot) : null, row.PeriodEnd, row.DenialCode, ConsumptionId: row.Id);
    private static void Validate(AllowanceConsumeInput input)
    {
        Rules.Require(input.TenantId != Guid.Empty && input.CompanyId != Guid.Empty && input.Quantity > 0
            && !string.IsNullOrWhiteSpace(input.BenefitCode) && input.BenefitCode.Length <= 80
            && !string.IsNullOrWhiteSpace(input.IdempotencyKey) && input.IdempotencyKey.Length <= 128
            && !string.IsNullOrWhiteSpace(input.SourceReference) && input.SourceReference.Length <= 200
            && !string.IsNullOrWhiteSpace(input.SourceService) && input.SourceService.Length <= 100,
            400, "INVALID_BENEFIT_REQUEST");
    }
    public Task<AllowanceDecision> ConsumeAsync(AllowanceConsumeInput input, CancellationToken ct)
    {
        Validate(input);
        return store.SerializedAsync(input.TenantId, async () =>
        {
            await MembershipRules.TenantAsync(tenants, input.TenantId, ct);
            var operation = OperationKey(input.SourceService, input.IdempotencyKey);
            var attempts = await store.ListAsync<MembershipAllowanceUsage>(x => x.OperationKey == operation && x.ReleasesUsageId == null, ct);
            var previous = attempts.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.IdempotencyKey).FirstOrDefault();
            if (previous is not null)
            {
                Rules.Require(previous.TenantId == input.TenantId && previous.CompanyId == input.CompanyId
                    && previous.BenefitCode == input.BenefitCode && previous.SourceReference == input.SourceReference
                    && previous.RequestedQuantity == input.Quantity, 409, "BENEFIT_IDEMPOTENCY_CONFLICT");
                if (!previous.Allowed || await store.FindAsync<MembershipAllowanceUsage>(x => x.ReleasesUsageId == previous.Id, ct) is null)
                    return Decision(previous) with { Duplicate = true };
                // A compensating release permits a retry reservation; ordinary replays never consume again.
            }
            var (member, term) = await ActiveAsync(input.TenantId, input.CompanyId, ct);
            var rule = PackageAllowances.Find(input.BenefitCode)
                ?? throw new BusinessException(400, "INVALID_PACKAGE_ALLOWANCE");
            Rules.Require(rule.SourceService == input.SourceService, 403, "BENEFIT_CALLER_FORBIDDEN");
            var version = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct)
                ?? throw new BusinessException(503, "PACKAGE_VERSION_NOT_FOUND");
            var limit = rule.Limit(version);
            if (rule.Code == PackageAllowances.AiQuestions)
                limit = await EffectiveQuestionLimitAsync(input.TenantId, limit, ct);
            var included = limit != 0;
            var period = MembershipAllowanceFields.Period(rule, member, clock.GetUtcNow());
            var used = rule.Code == "AI_ASSISTANT_QUESTION"
                ? await MonthlyQuestionUsage.ReadAsync(store,input.TenantId,member.MembershipId,period.Start,period.End!.Value,ct)
                : (await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == member.MembershipId
                    && x.BenefitCode == rule.Code && x.PeriodStart == period.Start, ct)).Sum(x => x.Quantity);
            Rules.Require(used >= 0, 503, "BENEFIT_USAGE_INVALID");
            var allowed = included && (limit is null || input.Quantity <= limit.Value - used);
            var after = allowed ? checked(used + input.Quantity) : used;
            var row = new MembershipAllowanceUsage { Id = Guid.NewGuid(), TenantId = input.TenantId, CompanyId = input.CompanyId,
                MembershipId = member.MembershipId, SubscriptionId = term.SubscriptionId, BenefitCode = rule.Code,
                PeriodStart = period.Start, PeriodEnd = period.End, Quantity = allowed ? input.Quantity : 0, RequestedQuantity = input.Quantity,
                SourceService = input.SourceService, SourceReference = input.SourceReference, OperationKey = operation,
                IdempotencyKey = operation + ":" + attempts.Count.ToString("D10"), Allowed = allowed,
                DenialCode = allowed ? null : included ? "MEMBERSHIP_BENEFIT_LIMIT_REACHED" : "MEMBERSHIP_BENEFIT_NOT_INCLUDED",
                LimitSnapshot = limit, UsedSnapshot = after,
                CreatedAt = clock.GetUtcNow() };
            store.Add(row); await store.SaveAsync(ct); return Decision(row);
        }, ct);
    }
    public Task<int> RegisterExistingConcurrentAsync(AllowanceBaselineInput input, CancellationToken ct) =>
        store.SerializedAsync(input.TenantId, async () =>
        {
            var references = input.SourceReferences ?? throw new BusinessException(400, "INVALID_BENEFIT_REQUEST");
            Rules.Require(references.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 200),
                400, "INVALID_BENEFIT_REQUEST");
            var (member, term) = await ActiveAsync(input.TenantId, input.CompanyId, ct);
            var rule = PackageAllowances.Find(input.BenefitCode)
                ?? throw new BusinessException(400, "INVALID_PACKAGE_ALLOWANCE");
            Rules.Require(rule.SourceService == input.SourceService && rule.IsConcurrent, 403, "BENEFIT_CALLER_FORBIDDEN");
            var period = MembershipAllowanceFields.Period(rule, member, clock.GetUtcNow());
            var rows = (await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == member.MembershipId
                && x.BenefitCode == input.BenefitCode && x.SourceService == input.SourceService, ct)).ToList();
            var count = 0;
            foreach (var reference in references.Distinct())
            {
                if (rows.Any(x => x.SourceReference == reference && (x.Quantity > 0 || x.IsReleaseTombstone))) continue;
                // Source-owned resources already ACTIVE before rollout are accounted for even above a new limit.
                // Never remove in-flight reservations while reconciling a source snapshot.
                var operation = OperationKey(input.SourceService, $"baseline:{input.TenantId:N}:{input.CompanyId:N}:{input.BenefitCode}:{reference}");
                var row = new MembershipAllowanceUsage { Id = Guid.NewGuid(), TenantId = input.TenantId, CompanyId = input.CompanyId,
                    MembershipId = member.MembershipId, SubscriptionId = term.SubscriptionId, BenefitCode = rule.Code,
                    PeriodStart = period.Start, PeriodEnd = period.End, Quantity = 1, RequestedQuantity = 1,
                    SourceService = input.SourceService, SourceReference = reference, OperationKey = operation,
                    IdempotencyKey = operation + ":" + rows.Count(x => x.OperationKey == operation).ToString("D10"),
                    Allowed = true, UsedSnapshot = rows.Where(x => x.PeriodStart == period.Start).Sum(x => x.Quantity) + 1,
                    CreatedAt = clock.GetUtcNow() };
                store.Add(row); rows.Add(row); count++;
            }
            await store.SaveAsync(ct); return count;
        }, ct);
    public Task<AllowanceDecision> ReleaseAsync(AllowanceConsumeInput input, CancellationToken ct)
    {
        Validate(input);
        return store.SerializedAsync(input.TenantId, async () =>
        {
            var operation = OperationKey(input.SourceService, input.IdempotencyKey);
            var previous = await store.FindAsync<MembershipAllowanceUsage>(x => x.OperationKey == operation && (x.ReleasesUsageId != null || x.IsReleaseTombstone), ct);
            if (previous is not null)
            {
                Rules.Require(previous.TenantId == input.TenantId && previous.CompanyId == input.CompanyId
                    && previous.BenefitCode == input.BenefitCode && previous.SourceReference == input.SourceReference
                    && previous.RequestedQuantity == input.Quantity, 409, "BENEFIT_IDEMPOTENCY_CONFLICT");
                return Decision(previous);
            }
            var rows = await store.ListAsync<MembershipAllowanceUsage>(x => x.TenantId == input.TenantId
                && x.CompanyId == input.CompanyId && x.BenefitCode == input.BenefitCode
                && x.SourceService == input.SourceService && x.SourceReference == input.SourceReference, ct);
            var released = rows.Where(x => x.ReleasesUsageId != null).Select(x => x.ReleasesUsageId).ToHashSet();
            var origin = rows.Where(x => x.Quantity > 0 && !released.Contains(x.Id) && (input.ConsumptionId == null || x.Id == input.ConsumptionId))
                .OrderByDescending(x => x.CreatedAt).FirstOrDefault();
            if (origin is null)
            {
                var old = rows.Where(x => x.ReleasesUsageId != null || x.IsReleaseTombstone)
                    .OrderByDescending(x => x.CreatedAt).FirstOrDefault();
                if (old is not null) return Decision(old);
                var rule = PackageAllowances.Find(input.BenefitCode)
                    ?? throw new BusinessException(400, "INVALID_PACKAGE_ALLOWANCE");
                Rules.Require(rule.SourceService == input.SourceService, 403, "BENEFIT_CALLER_FORBIDDEN");
                if (!rule.IsConcurrent) return new(true, null, 0, null, null);
                var member = await store.FindAsync<Membership>(x => x.TenantId == input.TenantId && x.CompanyId == input.CompanyId, ct);
                var terms = member is null ? [] : await store.ListAsync<MembershipPackageSubscription>(x =>
                    x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PAID, ct);
                var term = terms.OrderByDescending(x => x.StartsAt).FirstOrDefault();
                if (member is null || term is null) return new(true, null, 0, null, null);
                // A resource closed before initial reconciliation cannot be resurrected by a stale source snapshot.
                var tombstone = new MembershipAllowanceUsage { Id = Guid.NewGuid(), TenantId = input.TenantId,
                    CompanyId = input.CompanyId, MembershipId = member.MembershipId, SubscriptionId = term.SubscriptionId,
                    BenefitCode = input.BenefitCode, PeriodStart = member.CreatedAt, RequestedQuantity = input.Quantity,
                    SourceService = input.SourceService, SourceReference = input.SourceReference, OperationKey = operation,
                    IdempotencyKey = operation + ":retired", Allowed = true, IsReleaseTombstone = true, CreatedAt = clock.GetUtcNow() };
                store.Add(tombstone); await store.SaveAsync(ct); return Decision(tombstone);
            }
            Rules.Require(input.Quantity == origin.Quantity, 400, "BENEFIT_RELEASE_QUANTITY_MISMATCH");
            var used = (await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == origin.MembershipId
                && x.BenefitCode == origin.BenefitCode && x.PeriodStart == origin.PeriodStart, ct)).Sum(x => x.Quantity) - origin.Quantity;
            Rules.Require(used >= 0, 503, "BENEFIT_USAGE_INVALID");
            var release = new MembershipAllowanceUsage { Id = Guid.NewGuid(), TenantId = origin.TenantId, CompanyId = origin.CompanyId,
                MembershipId = origin.MembershipId, SubscriptionId = origin.SubscriptionId, BenefitCode = origin.BenefitCode,
                PeriodStart = origin.PeriodStart, PeriodEnd = origin.PeriodEnd, Quantity = -origin.Quantity, RequestedQuantity = input.Quantity,
                SourceService = origin.SourceService, SourceReference = origin.SourceReference, ReleasesUsageId = origin.Id,
                OperationKey = operation, IdempotencyKey = origin.Id.ToString("N") + ":release",
                Allowed = true, LimitSnapshot = origin.LimitSnapshot, UsedSnapshot = used,
                CreatedAt = clock.GetUtcNow() };
            store.Add(release); await store.SaveAsync(ct); return Decision(release);
        }, ct);
    }
    public async Task<MembershipAllowancesView> UsageAsync(Guid tenant, Guid company, bool association, CancellationToken ct)
    {
        if (association) await actor.AssociationAsync(tenant, ct); else await actor.OwnerAsync(company, ct);
        return await ReadUsageAsync(tenant, company, ct);
    }
    public async Task<MembershipAllowancesView> ReadUsageAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        var (member, term) = await ActiveAsync(tenant, company, ct);
        var version = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct)
            ?? throw new BusinessException(503, "PACKAGE_VERSION_NOT_FOUND");
        var entries = await store.ListAsync<MembershipAllowanceUsage>(x => x.MembershipId == member.MembershipId, ct);
        var questionCap = await QuestionLimitAsync(tenant, ct);
        var views = PackageAllowances.Rules.Select(rule =>
        {
            var limit = rule.Code == PackageAllowances.AiQuestions ? Math.Min(version.AiQuestionsPerMonth ?? questionCap, questionCap) : rule.Limit(version);
            var period = MembershipAllowanceFields.Period(rule, member, clock.GetUtcNow());
            var used = rule.Code == PackageAllowances.AiQuestions
                ? MonthlyQuestionUsage.Count(entries.Where(x => x.BenefitCode == rule.Code).ToArray(), period.Start, period.End!.Value)
                : entries.Where(x => x.BenefitCode == rule.Code && x.PeriodStart == period.Start).Sum(x => x.Quantity);
            return new MembershipAllowanceView(rule.FieldName, rule.Name, rule.Unit, limit, used,
                limit is { } maximum ? Math.Max(0, maximum - used) : null, period.End);
        }).ToArray();
        return new(tenant, company, member.MembershipId, term.SubscriptionId, views,
            assistant is not null && questionCap > 0 && version.AiQuestionsPerMonth is not 0
                ? await assistant.MaxQuestionCharsAsync(tenant, ct) : null);
    }
}
