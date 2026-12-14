using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
public sealed class MembershipPromotionActions(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyQueryStore queries)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly ICompanyQueryStore queries = queries;
    public Task<long> CountAsync(Guid id, CancellationToken ct) => queries.CountAsync<MembershipPackageSubscription>(x => x.PromotionId == id && x.Status != PackageSubscriptionStatus.VOID, ct);
    public async Task<int> RedemptionsAsync(Guid id, CancellationToken ct) => (int)await CountAsync(id, ct);
    public async Task<MembershipPackage> PackageAsync(Guid tenantId, Guid packageId, CancellationToken ct)
    {
        var package = await store.FindAsync<MembershipPackage>(x => x.TenantId == tenantId && x.PackageId == packageId, ct) ?? throw new BusinessException(404, "PACKAGE_NOT_FOUND");
        Rules.Require(package.Status == ActiveStatus.ACTIVE && package.CurrentVersionId != null && package.Price > 0, 409, "PACKAGE_NOT_ACTIVE");
        return package;
    }

    public async Task<MembershipPackagePromotion> PromotionAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && x.PromotionId == id, ct) ?? throw new BusinessException(404, "PROMOTION_NOT_FOUND");
    }

    public async Task NoOverlapAsync(Guid tenantId, Guid packageId, Guid? self, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken ct)
    {
        var others = await store.ListAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && x.PackageId == packageId && (self == null || x.PromotionId != self), ct);
        Rules.Require(!others.Any(x => MembershipPackagePromotionRules.Overlaps(x, startsAt, endsAt)), 409, "PROMOTION_PERIOD_OVERLAP");
    }

    /// <summary>Formerly the internal request PromotionApplicableQuery.</summary>
    /// <param name="membershipId">The buyer. Only use before the latest departure disqualifies a returning member.</param>
    public async Task<MembershipPackagePromotion?> PromotionApplicableAsync(Guid tenantId, Guid packageId, PackagePurchaseKind kind, DateTimeOffset now, CancellationToken ct, Guid? membershipId = null){
        var candidates = await store.ListAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && x.PackageId == packageId && x.EndedAt == null && x.StartsAt <= now && now < x.EndsAt, ct);
        foreach (var promotion in candidates.Where(x => MembershipPackagePromotionRules.AppliesTo(x, kind)))
            if ((promotion.RedemptionLimit is not { } limit || await RedemptionsAsync(promotion.PromotionId, ct) < limit) && !await UsedByAsync(promotion.PromotionId, membershipId, ct))
                return promotion;
        return null;
    }

    /// <summary>Only non-void purchases before the latest departure count as prior membership use.</summary>
    public async Task<bool> UsedByAsync(Guid promotionId, Guid? membershipId, CancellationToken ct)
    {
        if (membershipId is not { } id)
            return false;

        var departures = await store.ListAsync<MembershipHistory>(
            x => x.MembershipId == id && x.ToStatus == MembershipStatus.CANCELLED, ct);
        if (departures.Count == 0)
            return false;

        var lastDeparture = departures.Max(x => x.OccurredAt);
        return await queries.CountAsync<MembershipPackageSubscription>(x =>
            x.MembershipId == id && x.PromotionId == promotionId &&
            x.Status != PackageSubscriptionStatus.VOID && x.CreatedAt < lastDeparture, ct) > 0;
    }

    /// <summary>Formerly the internal request PromotionCreateCommand.</summary>
    public Task<PromotionView> PromotionCreateAsync(Guid tenantId, PromotionInput input, CancellationToken ct){
        return store.SerializedAsync(tenantId, async () =>
        {
            await actor.AssociationAsync(tenantId, ct);
            var package = await PackageAsync(tenantId, input.PackageId, ct);
            var now = clock.GetUtcNow();
            var startsAt = input.StartsAt is { } start && start > now ? start : now;
            PromotionRules.Terms(input, package.Price ?? 0);
            PromotionRules.Period(startsAt, input.EndsAt, now);
            await NoOverlapAsync(tenantId, package.PackageId, null, startsAt, input.EndsAt, ct);
            var promotion = new MembershipPackagePromotion
            {
                PromotionId = Guid.NewGuid(),
                TenantId = tenantId,
                PackageId = package.PackageId,
                Name = PromotionRules.Name(input.Name),
                DiscountType = input.DiscountType!.Value,
                DiscountValue = input.DiscountValue,
                MaxDiscountAmount = input.MaxDiscountAmount,
                AppliesToNewPurchase = input.AppliesToNewPurchase,
                AppliesToRenewal = input.AppliesToRenewal,
                StartsAt = startsAt,
                EndsAt = input.EndsAt,
                RedemptionLimit = input.RedemptionLimit,
                CreatedByAccountId = actor.AccountId,
                CreatedAt = now,
                UpdatedAt = now
            };
            store.Add(promotion);
            await store.SaveAsync(ct);
            return new PromotionView(promotion, MembershipPackagePromotionRules.State(promotion, 0, now), 0);
        }, ct);
    }

    /// <summary>Formerly the internal request PromotionHydrateCommand.</summary>
    /// <param name="membershipId">The viewing member. Hide promotions redeemed before the latest departure.</param>
    public async Task PromotionHydrateAsync(IReadOnlyList<MembershipPackage> packages, CancellationToken ct, Guid? membershipId = null){
        if (packages.Count == 0)
            return;
        var now = clock.GetUtcNow();
        var ids = packages.Select(x => x.PackageId).ToArray();
        var running = await store.ListAsync<MembershipPackagePromotion>(x => ids.Contains(x.PackageId) && x.EndedAt == null && x.StartsAt <= now && now < x.EndsAt, ct);
        foreach (var package in packages)
        {
            var promotion = running.FirstOrDefault(x => x.PackageId == package.PackageId);
            if (promotion is null || package.Price is not { } price)
            {
                package.Promotion = null;
                continue;
            }

            var used = await RedemptionsAsync(promotion.PromotionId, ct);
            var remaining = promotion.RedemptionLimit is { } limit ? Math.Max(limit - used, 0) : (int? )null;
            if (remaining == 0 || await UsedByAsync(promotion.PromotionId, membershipId, ct))
            {
                package.Promotion = null;
                continue;
            }

            var discount = MembershipPackagePromotionRules.Discount(promotion, price);
            package.Promotion = discount == 0 ? null : new PackagePromotionOffer(promotion.PromotionId, promotion.Name, promotion.DiscountType, promotion.DiscountValue, promotion.MaxDiscountAmount, promotion.EndsAt, remaining, promotion.AppliesToNewPurchase ? discount : null, promotion.AppliesToRenewal ? discount : null);
        }
    }

    /// <summary>Formerly the internal request PromotionUpdateCommand.</summary>
    public Task<PromotionView> PromotionUpdateAsync(Guid tenantId, Guid id, PromotionInput input, CancellationToken ct){
        return store.SerializedAsync(tenantId, async () =>
        {
            var promotion = await PromotionAsync(tenantId, id, ct);
            var now = clock.GetUtcNow();
            Rules.Require(now < MembershipPackagePromotionRules.EffectiveEnd(promotion), 409, "PROMOTION_ENDED");
            Rules.Require(input.PackageId == promotion.PackageId, 409, "PROMOTION_PACKAGE_IMMUTABLE");
            var used = await RedemptionsAsync(id, ct);
            var name = PromotionRules.Name(input.Name);
            if (promotion.StartsAt <= now)
            {
                // Purchases already made under these terms must stay comparable with later ones.
                Rules.Require(input.DiscountType == promotion.DiscountType && input.DiscountValue == promotion.DiscountValue && input.MaxDiscountAmount == promotion.MaxDiscountAmount && input.AppliesToNewPurchase == promotion.AppliesToNewPurchase && input.AppliesToRenewal == promotion.AppliesToRenewal && (input.StartsAt is null || input.StartsAt == promotion.StartsAt), 409, "PROMOTION_TERMS_LOCKED");
                Rules.Require(input.RedemptionLimit is null or (>= 1 and <= 1_000_000), 400, "INVALID_PROMOTION_LIMIT");
            }
            else
            {
                var package = await PackageAsync(tenantId, promotion.PackageId, ct);
                PromotionRules.Terms(input, package.Price ?? 0);
                promotion.StartsAt = input.StartsAt is { } start && start > now ? start : now;
                promotion.DiscountType = input.DiscountType!.Value;
                promotion.DiscountValue = input.DiscountValue;
                promotion.MaxDiscountAmount = input.MaxDiscountAmount;
                promotion.AppliesToNewPurchase = input.AppliesToNewPurchase;
                promotion.AppliesToRenewal = input.AppliesToRenewal;
            }

            Rules.Require(input.RedemptionLimit is null || input.RedemptionLimit >= used, 409, "PROMOTION_LIMIT_BELOW_REDEMPTIONS");
            PromotionRules.Period(promotion.StartsAt, input.EndsAt, now);
            await NoOverlapAsync(tenantId, promotion.PackageId, promotion.PromotionId, promotion.StartsAt, input.EndsAt, ct);
            promotion.Name = name;
            promotion.EndsAt = input.EndsAt;
            promotion.RedemptionLimit = input.RedemptionLimit;
            promotion.UpdatedAt = now;
            await store.SaveAsync(ct);
            return new PromotionView(promotion, MembershipPackagePromotionRules.State(promotion, used, now), used);
        }, ct);
    }
}
