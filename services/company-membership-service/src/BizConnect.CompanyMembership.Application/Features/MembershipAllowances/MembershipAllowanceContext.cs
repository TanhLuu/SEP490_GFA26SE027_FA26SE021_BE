using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public abstract class MembershipAllowanceContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly ITargetTenantValidation tenants = tenants;
    protected readonly MediatR.ISender mediator = mediator;
    protected readonly IPlatformMembershipQuota? platformQuota = platformQuota;
    protected readonly IAiAssistantClient? assistant = assistant;
    protected async Task<long> EffectiveQuestionLimitAsync(Guid tenant, long? packageLimit, CancellationToken ct)
    {
        var ceiling = await mediator.Send(new BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Queries.AllowanceQuestionLimit.AllowanceQuestionLimitQuery(tenant), ct);
        return Math.Min(packageLimit ?? ceiling, ceiling);
    }

    protected async Task<(Membership Member, MembershipPackageSubscription Term)> ActiveAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        await MembershipRules.TenantAsync(tenants, tenant, ct);
        var now = clock.GetUtcNow();
        Rules.Require(await store.FindAsync<Company>(x => x.CompanyId == company && x.Status == CompanyStatus.ACTIVE, ct)is not null, 403, "ACTIVE_COMPANY_REQUIRED");
        var member = await store.FindAsync<Membership>(x => x.TenantId == tenant && x.CompanyId == company && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now) && (x.EndsAt == null || x.EndsAt > now), ct) ?? throw new BusinessException(403, "MEMBERSHIP_NOT_ACTIVE");
        var term = await store.FindAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now, ct) ?? throw new BusinessException(403, "MEMBERSHIP_NOT_ACTIVE");
        return (member, term);
    }

    protected static string OperationKey(string service, string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(service + "\n" + key))).ToLowerInvariant();
    protected static AllowanceDecision Decision(MembershipAllowanceUsage row) => new(row.Allowed, row.LimitSnapshot, row.UsedSnapshot, row.LimitSnapshot is { } maximum ? Math.Max(0, maximum - row.UsedSnapshot) : null, row.PeriodEnd, row.DenialCode, ConsumptionId: row.Id);
    protected static void Validate(AllowanceConsumeInput input)
    {
        Rules.Require(input.TenantId != Guid.Empty && input.CompanyId != Guid.Empty && input.Quantity > 0 && !string.IsNullOrWhiteSpace(input.BenefitCode) && input.BenefitCode.Length <= 80 && !string.IsNullOrWhiteSpace(input.IdempotencyKey) && input.IdempotencyKey.Length <= 128 && !string.IsNullOrWhiteSpace(input.SourceReference) && input.SourceReference.Length <= 200 && !string.IsNullOrWhiteSpace(input.SourceService) && input.SourceService.Length <= 100, 400, "INVALID_BENEFIT_REQUEST");
    }
}
