using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Security.Cryptography;
using System.Text;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances.Commands.AllowanceRelease;
public sealed class AllowanceReleaseCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenants, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null, IAiAssistantClient? assistant = null) : MembershipAllowanceContext(store, actor, clock, tenants, mediator, platformQuota, assistant), IRequestHandler<AllowanceReleaseCommand, AllowanceDecision>
{
    public Task<AllowanceDecision> Handle(AllowanceReleaseCommand request, CancellationToken ct)
    {
        var input = request.input;
        Validate(input);
        return store.SerializedAsync(input.TenantId, async () =>
        {
            var operation = OperationKey(input.SourceService, input.IdempotencyKey);
            var previous = await store.FindAsync<MembershipAllowanceUsage>(x => x.OperationKey == operation && (x.ReleasesUsageId != null || x.IsReleaseTombstone), ct);
            if (previous is not null)
            {
                Rules.Require(previous.TenantId == input.TenantId && previous.CompanyId == input.CompanyId && previous.BenefitCode == input.BenefitCode && previous.SourceReference == input.SourceReference && previous.RequestedQuantity == input.Quantity, 409, "BENEFIT_IDEMPOTENCY_CONFLICT");
                return Decision(previous);
            }

            var rows = await store.ListAsync<MembershipAllowanceUsage>(x => x.TenantId == input.TenantId && x.CompanyId == input.CompanyId && x.BenefitCode == input.BenefitCode && x.SourceService == input.SourceService && x.SourceReference == input.SourceReference, ct);
            var released = rows.Where(x => x.ReleasesUsageId != null).Select(x => x.ReleasesUsageId).ToHashSet();
            var origin = rows.Where(x => x.Quantity > 0 && !released.Contains(x.Id) && (input.ConsumptionId == null || x.Id == input.ConsumptionId)).OrderByDescending(x => x.CreatedAt).FirstOrDefault();
            if (origin is null)
            {
                var old = rows.Where(x => x.ReleasesUsageId != null || x.IsReleaseTombstone).OrderByDescending(x => x.CreatedAt).FirstOrDefault();
                if (old is not null)
                    return Decision(old);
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
                return Decision(tombstone);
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
            return Decision(release);
        }, ct);
    }
}
