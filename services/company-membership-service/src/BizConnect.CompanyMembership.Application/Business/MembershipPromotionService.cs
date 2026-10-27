using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class PromotionInput
{
    public Guid PackageId { get; init; }
    [Required, StringLength(150)] public string Name { get; init; } = "";
    [Required] public PromotionDiscountType? DiscountType { get; init; }
    public decimal DiscountValue { get; init; }
    public decimal? MaxDiscountAmount { get; init; }
    public bool AppliesToNewPurchase { get; init; }
    public bool AppliesToRenewal { get; init; }
    /// <summary>Null starts it now.</summary>
    public DateTimeOffset? StartsAt { get; init; }
    public DateTimeOffset EndsAt { get; init; }
    public int? RedemptionLimit { get; init; }
}
/// <summary>State: SCHEDULED, RUNNING, FULL (limit reached), ENDED. Redemptions: purchases holding it (unpaid or paid).</summary>
public sealed record PromotionView(MembershipPackagePromotion Promotion, string State, int Redemptions);
public static class PurchaseKinds
{
    /// <summary>Renewal: buying the same package again after at least one paid term; anything else (first package or a
    /// switch to another package) is a new purchase.</summary>
    public static PackagePurchaseKind Of(Membership member, Guid packageId) =>
        member.EndsAt is not null && member.PackageId == packageId ? PackagePurchaseKind.RENEWAL : PackagePurchaseKind.NEW_PURCHASE;
}

public static class PromotionRules
{
    private const decimal MaxMoney = 9999999999999999m;
    private static bool Money(decimal value) => value > 0 && value <= MaxMoney && decimal.Truncate(value) == value;
    /// <summary>The amount range PayOS accepts for one checkout (VND).</summary>
    public const decimal MinPayable = 1_000m, MaxPayable = 50_000_000m;
    public static bool Payable(decimal amount) => amount is >= MinPayable and <= MaxPayable && decimal.Truncate(amount) == amount;

    /// <summary>Money taken off <paramref name="price"/>; whole currency units, never the full price (a purchase always pays something).</summary>
    public static decimal Discount(MembershipPackagePromotion promotion, decimal price)
    {
        var amount = promotion.DiscountType == PromotionDiscountType.PERCENT
            ? decimal.Round(price * promotion.DiscountValue / 100m, 0, MidpointRounding.AwayFromZero)
            : promotion.DiscountValue;
        if (promotion.MaxDiscountAmount is { } cap) amount = Math.Min(amount, cap);
        return amount > 0 && amount < price ? amount : 0;
    }
    public static bool AppliesTo(MembershipPackagePromotion promotion, PackagePurchaseKind kind) =>
        kind == PackagePurchaseKind.RENEWAL ? promotion.AppliesToRenewal : promotion.AppliesToNewPurchase;
    public static DateTimeOffset EffectiveEnd(MembershipPackagePromotion promotion) =>
        promotion.EndedAt is { } ended && ended < promotion.EndsAt ? ended : promotion.EndsAt;
    public static bool Running(MembershipPackagePromotion promotion, DateTimeOffset now) =>
        promotion.StartsAt <= now && now < EffectiveEnd(promotion);
    public static string State(MembershipPackagePromotion promotion, int redemptions, DateTimeOffset now) =>
        now >= EffectiveEnd(promotion) ? "ENDED" : promotion.StartsAt > now ? "SCHEDULED"
            : promotion.RedemptionLimit is { } limit && redemptions >= limit ? "FULL" : "RUNNING";

    /// <summary>Validates the discount terms against the package's current price.</summary>
    public static void Terms(PromotionInput input, decimal price)
    {
        Rules.Require(input.DiscountType is { } type && Enum.IsDefined(type), 400, "INVALID_PROMOTION_DISCOUNT");
        if (input.DiscountType == PromotionDiscountType.PERCENT)
            Rules.Require(input.DiscountValue > 0 && input.DiscountValue < 100 && decimal.Round(input.DiscountValue, 2) == input.DiscountValue &&
                (input.MaxDiscountAmount is null || Money(input.MaxDiscountAmount.Value)), 400, "INVALID_PROMOTION_DISCOUNT");
        else
        {
            Rules.Require(Money(input.DiscountValue) && input.MaxDiscountAmount is null, 400, "INVALID_PROMOTION_DISCOUNT");
            Rules.Require(input.DiscountValue < price, 400, "PROMOTION_DISCOUNT_EXCEEDS_PRICE");
        }
        var discount = Discount(new MembershipPackagePromotion { DiscountType = input.DiscountType!.Value, DiscountValue = input.DiscountValue,
            MaxDiscountAmount = input.MaxDiscountAmount }, price);
        Rules.Require(Payable(price - discount), 400, "PROMOTION_PRICE_OUT_OF_RANGE");
        Rules.Require(input.AppliesToNewPurchase || input.AppliesToRenewal, 400, "PROMOTION_PURCHASE_KIND_REQUIRED");
        Rules.Require(input.RedemptionLimit is null or (>= 1 and <= 1_000_000), 400, "INVALID_PROMOTION_LIMIT");
    }
    public static string Name(string? name)
    {
        var value = name?.Trim() ?? "";
        Rules.Require(value.Length is >= 1 and <= 150, 400, "INVALID_PROMOTION_NAME");
        return value;
    }
    public static void Period(DateTimeOffset startsAt, DateTimeOffset endsAt, DateTimeOffset now) =>
        Rules.Require(endsAt > startsAt && endsAt > now, 400, "INVALID_PROMOTION_PERIOD");
    /// <summary>One promotion per package at any moment, so a purchase never has to choose between two.</summary>
    public static bool Overlaps(MembershipPackagePromotion other, DateTimeOffset startsAt, DateTimeOffset endsAt) =>
        other.StartsAt < endsAt && startsAt < EffectiveEnd(other);
}

/// <summary>Association-managed package promotions and the discount a purchase receives.</summary>
/// <remarks>Writes and purchases serialize on the tenant, so a redemption limit cannot be exceeded by concurrent buyers.
/// Discount terms (type, value, ceiling, purchase kinds, start) lock once a promotion has started; only its name, end and limit
/// can change afterwards, and an early end is permanent.</remarks>
public sealed class MembershipPromotionService(ICompanyStore store, IBusinessActor actor, TimeProvider clock)
{
    public async Task<IReadOnlyList<PromotionView>> ListAsync(Guid tenantId, Guid? packageId, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        var rows = await store.ListAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && (packageId == null || x.PackageId == packageId), ct);
        var now = clock.GetUtcNow();
        var views = new List<PromotionView>();
        foreach (var row in rows.OrderByDescending(x => x.StartsAt))
        {
            var used = await RedemptionsAsync(row.PromotionId, ct);
            views.Add(new(row, PromotionRules.State(row, used, now), used));
        }
        return views;
    }

    public Task<PromotionView> CreateAsync(Guid tenantId, PromotionInput input, CancellationToken ct) => store.SerializedAsync(tenantId, async () =>
    {
        await actor.AssociationAsync(tenantId, ct);
        var package = await PackageAsync(tenantId, input.PackageId, ct);
        var now = clock.GetUtcNow();
        var startsAt = input.StartsAt is { } start && start > now ? start : now;
        PromotionRules.Terms(input, package.Price ?? 0);
        PromotionRules.Period(startsAt, input.EndsAt, now);
        await NoOverlapAsync(tenantId, package.PackageId, null, startsAt, input.EndsAt, ct);
        var promotion = new MembershipPackagePromotion { PromotionId = Guid.NewGuid(), TenantId = tenantId, PackageId = package.PackageId,
            Name = PromotionRules.Name(input.Name), DiscountType = input.DiscountType!.Value, DiscountValue = input.DiscountValue,
            MaxDiscountAmount = input.MaxDiscountAmount, AppliesToNewPurchase = input.AppliesToNewPurchase, AppliesToRenewal = input.AppliesToRenewal,
            StartsAt = startsAt, EndsAt = input.EndsAt, RedemptionLimit = input.RedemptionLimit, CreatedByAccountId = actor.AccountId,
            CreatedAt = now, UpdatedAt = now };
        store.Add(promotion);
        await store.SaveAsync(ct);
        return new PromotionView(promotion, PromotionRules.State(promotion, 0, now), 0);
    }, ct);

    public Task<PromotionView> UpdateAsync(Guid tenantId, Guid id, PromotionInput input, CancellationToken ct) => store.SerializedAsync(tenantId, async () =>
    {
        var promotion = await PromotionAsync(tenantId, id, ct);
        var now = clock.GetUtcNow();
        Rules.Require(now < PromotionRules.EffectiveEnd(promotion), 409, "PROMOTION_ENDED");
        Rules.Require(input.PackageId == promotion.PackageId, 409, "PROMOTION_PACKAGE_IMMUTABLE");
        var used = await RedemptionsAsync(id, ct);
        var name = PromotionRules.Name(input.Name);
        if (promotion.StartsAt <= now)
        {
            // Purchases already made under these terms must stay comparable with later ones.
            Rules.Require(input.DiscountType == promotion.DiscountType && input.DiscountValue == promotion.DiscountValue &&
                input.MaxDiscountAmount == promotion.MaxDiscountAmount && input.AppliesToNewPurchase == promotion.AppliesToNewPurchase &&
                input.AppliesToRenewal == promotion.AppliesToRenewal && (input.StartsAt is null || input.StartsAt == promotion.StartsAt),
                409, "PROMOTION_TERMS_LOCKED");
            Rules.Require(input.RedemptionLimit is null or (>= 1 and <= 1_000_000), 400, "INVALID_PROMOTION_LIMIT");
        }
        else
        {
            var package = await PackageAsync(tenantId, promotion.PackageId, ct);
            PromotionRules.Terms(input, package.Price ?? 0);
            promotion.StartsAt = input.StartsAt is { } start && start > now ? start : now;
            promotion.DiscountType = input.DiscountType!.Value; promotion.DiscountValue = input.DiscountValue;
            promotion.MaxDiscountAmount = input.MaxDiscountAmount;
            promotion.AppliesToNewPurchase = input.AppliesToNewPurchase; promotion.AppliesToRenewal = input.AppliesToRenewal;
        }
        Rules.Require(input.RedemptionLimit is null || input.RedemptionLimit >= used, 409, "PROMOTION_LIMIT_BELOW_REDEMPTIONS");
        PromotionRules.Period(promotion.StartsAt, input.EndsAt, now);
        await NoOverlapAsync(tenantId, promotion.PackageId, promotion.PromotionId, promotion.StartsAt, input.EndsAt, ct);
        promotion.Name = name; promotion.EndsAt = input.EndsAt; promotion.RedemptionLimit = input.RedemptionLimit; promotion.UpdatedAt = now;
        await store.SaveAsync(ct);
        return new PromotionView(promotion, PromotionRules.State(promotion, used, now), used);
    }, ct);

    /// <summary>Stops a running promotion now; purchases already made keep their discount.</summary>
    public Task<PromotionView> EndAsync(Guid tenantId, Guid id, CancellationToken ct) => store.SerializedAsync(tenantId, async () =>
    {
        var promotion = await PromotionAsync(tenantId, id, ct);
        var now = clock.GetUtcNow();
        Rules.Require(PromotionRules.Running(promotion, now), 409, "PROMOTION_NOT_RUNNING");
        promotion.EndedAt = now; promotion.UpdatedAt = now;
        await store.SaveAsync(ct);
        var used = await RedemptionsAsync(id, ct);
        return new PromotionView(promotion, PromotionRules.State(promotion, used, now), used);
    }, ct);

    /// <summary>Removes a promotion that has not started yet (nothing was bought with it).</summary>
    public Task<bool> DeleteAsync(Guid tenantId, Guid id, CancellationToken ct) => store.SerializedAsync(tenantId, async () =>
    {
        var promotion = await PromotionAsync(tenantId, id, ct);
        Rules.Require(promotion.StartsAt > clock.GetUtcNow() && await RedemptionsAsync(id, ct) == 0, 409, "PROMOTION_ALREADY_STARTED");
        store.Remove(promotion);
        await store.SaveAsync(ct);
        return true;
    }, ct);

    /// <summary>The promotion a purchase of <paramref name="packageId"/> of the given kind receives now, if any.</summary>
    /// <remarks>Call inside the tenant serialization of the purchase so the redemption count is current.</remarks>
    public async Task<MembershipPackagePromotion?> ApplicableAsync(Guid tenantId, Guid packageId, PackagePurchaseKind kind, DateTimeOffset now, CancellationToken ct)
    {
        var candidates = await store.ListAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && x.PackageId == packageId &&
            x.EndedAt == null && x.StartsAt <= now && now < x.EndsAt, ct);
        foreach (var promotion in candidates.Where(x => PromotionRules.AppliesTo(x, kind)))
            if (promotion.RedemptionLimit is not { } limit || await RedemptionsAsync(promotion.PromotionId, ct) < limit)
                return promotion;
        return null;
    }

    /// <summary>Running promotion of each package with the discount on its current price, for package listings.</summary>
    public async Task HydrateAsync(IReadOnlyList<MembershipPackage> packages, CancellationToken ct)
    {
        if (packages.Count == 0) return;
        var now = clock.GetUtcNow();
        var ids = packages.Select(x => x.PackageId).ToArray();
        var running = await store.ListAsync<MembershipPackagePromotion>(x => ids.Contains(x.PackageId) && x.EndedAt == null &&
            x.StartsAt <= now && now < x.EndsAt, ct);
        foreach (var package in packages)
        {
            var promotion = running.FirstOrDefault(x => x.PackageId == package.PackageId);
            if (promotion is null || package.Price is not { } price) { package.Promotion = null; continue; }
            var used = await RedemptionsAsync(promotion.PromotionId, ct);
            var remaining = promotion.RedemptionLimit is { } limit ? Math.Max(limit - used, 0) : (int?)null;
            if (remaining == 0) { package.Promotion = null; continue; }
            var discount = PromotionRules.Discount(promotion, price);
            package.Promotion = discount == 0 ? null : new PackagePromotionOffer(promotion.PromotionId, promotion.Name, promotion.DiscountType,
                promotion.DiscountValue, promotion.MaxDiscountAmount, promotion.EndsAt, remaining,
                promotion.AppliesToNewPurchase ? discount : null, promotion.AppliesToRenewal ? discount : null);
        }
    }

    private Task<long> CountAsync(Guid id, CancellationToken ct) =>
        store.CountAsync<MembershipPackageSubscription>(x => x.PromotionId == id && x.Status != PackageSubscriptionStatus.VOID, ct);
    private async Task<int> RedemptionsAsync(Guid id, CancellationToken ct) => (int)await CountAsync(id, ct);
    private async Task<MembershipPackage> PackageAsync(Guid tenantId, Guid packageId, CancellationToken ct)
    {
        var package = await store.FindAsync<MembershipPackage>(x => x.TenantId == tenantId && x.PackageId == packageId, ct)
            ?? throw new BusinessException(404, "PACKAGE_NOT_FOUND");
        Rules.Require(package.Status == ActiveStatus.ACTIVE && package.CurrentVersionId != null && package.Price > 0, 409, "PACKAGE_NOT_ACTIVE");
        return package;
    }
    private async Task<MembershipPackagePromotion> PromotionAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && x.PromotionId == id, ct)
            ?? throw new BusinessException(404, "PROMOTION_NOT_FOUND");
    }
    private async Task NoOverlapAsync(Guid tenantId, Guid packageId, Guid? self, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken ct)
    {
        var others = await store.ListAsync<MembershipPackagePromotion>(x => x.TenantId == tenantId && x.PackageId == packageId &&
            (self == null || x.PromotionId != self), ct);
        Rules.Require(!others.Any(x => PromotionRules.Overlaps(x, startsAt, endsAt)), 409, "PROMOTION_PERIOD_OVERLAP");
    }
}
