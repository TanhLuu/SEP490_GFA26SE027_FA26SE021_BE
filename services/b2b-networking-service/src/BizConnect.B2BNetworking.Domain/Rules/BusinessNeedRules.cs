using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;

namespace BizConnect.B2BNetworking.Domain.Rules;

public static class BusinessNeedRules
{
    /// <summary>A published post without a chosen end date is shown for this many days.</summary>
    public const int DefaultLifetimeDays = 30;
    public static BusinessNeedTradeDetails Trade(this BusinessNeed businessNeed) => new(businessNeed.Price, businessNeed.PriceBasis, businessNeed.Quantity, businessNeed.UnitId, businessNeed.Location, businessNeed.RequiredFrom, businessNeed.RequiredUntil,
        businessNeed.Specification, businessNeed.MinOrderQuantity, businessNeed.PackContentQuantity, businessNeed.PackContentUnitId);
    public static BusinessNeed Create(Guid companyId, Guid accountId, BusinessNeedDetails details,
        IReadOnlyCollection<Guid> scopes, DateTimeOffset now, DateTimeOffset? expiresAt = null)
    {
        if (companyId == Guid.Empty || accountId == Guid.Empty)
            throw new BusinessNeedRuleViolation("INVALID_NEED_OWNER");
        var normalized = BusinessNeedPolicy.Validate(details, scopes);
        var need = new BusinessNeed
        {
            BusinessNeedId = Guid.NewGuid(),
            CompanyId = companyId,
            CreatedByAccountId = accountId,
            CreatedAt = now.ToUniversalTime(),
            UpdatedAt = now.ToUniversalTime()
        };
        need.ValidateExpiry(expiresAt, now);
        need.ExpiresAt = expiresAt?.ToUniversalTime();
        need.SetDetails(details);
        need.ReplaceScopes(normalized, now);
        return need;
    }
    public static void Update(this BusinessNeed businessNeed, BusinessNeedDetails details, IReadOnlyCollection<Guid> scopes, long expectedVersion, DateTimeOffset now,
        DateTimeOffset? expiresAt = null, bool changeExpiry = false)
    {
        businessNeed.CheckVersion(expectedVersion);
        businessNeed.RequireEditable();
        businessNeed.RequireDisplayNotEnded(now);
        if (businessNeed.Status == BusinessNeedStatus.ACTIVE) ValidateDeliveryForPublication(details.Trade ?? businessNeed.Trade(), now);
        if (changeExpiry) businessNeed.SetExpiry(expiresAt, now);
        var normalized = BusinessNeedPolicy.Validate(details, scopes);
        businessNeed.SetDetails(details with { Trade = details.Trade ?? businessNeed.Trade() });
        businessNeed.ReplaceScopes(normalized, now);
        businessNeed.RecordFirstActivation(now);
        businessNeed.Touch(now);
    }
    public static void Activate(this BusinessNeed businessNeed, long expectedVersion, DateTimeOffset now)
    {
        businessNeed.CheckVersion(expectedVersion);
        if (businessNeed.Status is not (BusinessNeedStatus.DRAFT or BusinessNeedStatus.PAUSED)) throw new BusinessNeedRuleViolation("INVALID_NEED_TRANSITION");
        ProductCategoryRules.RequireId(businessNeed.ProductCategoryId);
        businessNeed.RequireDisplayNotEnded(now);
        ValidateDeliveryForPublication(businessNeed.Trade(), now);
        businessNeed.ValidateExpiry(businessNeed.ExpiresAt, now);
        businessNeed.ExpiresAt ??= DefaultExpiry(now);
        BusinessNeedPolicy.Validate(businessNeed.Details(), businessNeed.Scopes.Select(x => x.TenantId).ToArray());
        businessNeed.Status = BusinessNeedStatus.ACTIVE;
        businessNeed.RecordFirstActivation(now);
        businessNeed.Touch(now);
    }
    private static void ValidateDeliveryForPublication(BusinessNeedTradeDetails? trade, DateTimeOffset now)
    {
        if (trade?.RequiredUntil is { } deadline && deadline <= now)
            throw new BusinessNeedRuleViolation("NEED_DELIVERY_WINDOW_ELAPSED");
    }
    /// <summary>Only a draft is deleted: it was never published, so no partner, connection or introduction refers to it.</summary>
    public static void EnsureDeletable(this BusinessNeed businessNeed, long expectedVersion)
    {
        businessNeed.CheckVersion(expectedVersion);
        if (businessNeed.Status != BusinessNeedStatus.DRAFT) throw new BusinessNeedRuleViolation("INVALID_NEED_TRANSITION");
    }
    public static void RemoveMembershipScope(this BusinessNeed post, Guid tenant, DateTimeOffset now)
    {
        if (post.Status == BusinessNeedStatus.CLOSED || post.Scopes.RemoveAll(s => s.TenantId == tenant) == 0) return;
        if (post.Scopes.Count == 0 && post.Status == BusinessNeedStatus.ACTIVE)
            post.Status = BusinessNeedStatus.PAUSED;
        post.Touch(now);
    }

    public static void Pause(this BusinessNeed businessNeed, long expectedVersion, DateTimeOffset now)
    {
        businessNeed.CheckVersion(expectedVersion);
        businessNeed.RequireDisplayNotEnded(now);
        if (businessNeed.Status != BusinessNeedStatus.ACTIVE) throw new BusinessNeedRuleViolation("INVALID_NEED_TRANSITION");
        businessNeed.Status = BusinessNeedStatus.PAUSED;
        businessNeed.Touch(now);
    }
    public static void Close(this BusinessNeed businessNeed, long expectedVersion, DateTimeOffset now)
    {
        businessNeed.CheckVersion(expectedVersion);
        businessNeed.RequireEditable();
        businessNeed.Status = BusinessNeedStatus.CLOSED;
        businessNeed.Touch(now);
    }
    public static void ChangeExpiry(this BusinessNeed businessNeed, long expectedVersion, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        businessNeed.CheckVersion(expectedVersion); businessNeed.RequireEditable(); businessNeed.RequireDisplayNotEnded(now);
        if (expiresAt is null && businessNeed.Status != BusinessNeedStatus.DRAFT && businessNeed.ExpiresAt >= DefaultExpiry(now))
            throw new BusinessNeedRuleViolation("NEED_DISPLAY_EXTENSION_NOT_NEEDED", true);
        businessNeed.SetExpiry(expiresAt, now); businessNeed.Touch(now);
    }
    public static void CloseAutomatically(this BusinessNeed businessNeed, DateTimeOffset now)
    {
        if (!BusinessNeedPolicy.IsDisplayEnded(businessNeed.Status, businessNeed.ExpiresAt, now)) throw new BusinessNeedRuleViolation("NEED_DISPLAY_NOT_ENDED");
        businessNeed.Status = BusinessNeedStatus.CLOSED; businessNeed.Touch(now);
    }
    private static void SetExpiry(this BusinessNeed businessNeed, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        businessNeed.ValidateExpiry(expiresAt, now);
        businessNeed.ExpiresAt = expiresAt?.ToUniversalTime() ?? (businessNeed.Status == BusinessNeedStatus.DRAFT ? null : DefaultExpiry(now));
    }
    private static void ValidateExpiry(this BusinessNeed businessNeed, DateTimeOffset? expiresAt, DateTimeOffset now)
    {
        if (expiresAt.HasValue && expiresAt <= now) throw new BusinessNeedRuleViolation("INVALID_NEED_EXPIRY");
    }
    private static DateTimeOffset DefaultExpiry(DateTimeOffset now) => now.ToUniversalTime().AddDays(DefaultLifetimeDays);
    private static void RequireDisplayNotEnded(this BusinessNeed businessNeed, DateTimeOffset now)
    {
        if (BusinessNeedPolicy.IsDisplayEnded(businessNeed.Status, businessNeed.ExpiresAt, now)) throw new BusinessNeedRuleViolation("NEED_DISPLAY_ENDED", true);
    }
    public static BusinessNeedDetails Details(this BusinessNeed businessNeed) => new(businessNeed.Title, businessNeed.Description, businessNeed.NeedType.ToString(), businessNeed.Trade(), businessNeed.ProductCategoryId);
    private static void RequireEditable(this BusinessNeed businessNeed)
    {
        if (businessNeed.Status is not (BusinessNeedStatus.DRAFT or BusinessNeedStatus.ACTIVE or BusinessNeedStatus.PAUSED))
            throw new BusinessNeedRuleViolation("NEED_TERMINAL_STATE");
    }
    public static void CheckVersion(this BusinessNeed businessNeed, long expectedVersion)
    {
        if (expectedVersion < 0) throw new BusinessNeedRuleViolation("INVALID_EXPECTED_VERSION");
        if (expectedVersion != businessNeed.Version) throw new BusinessNeedRuleViolation("NEED_VERSION_CONFLICT", true);
        if (businessNeed.Version == long.MaxValue) throw new BusinessNeedRuleViolation("NEED_VERSION_EXHAUSTED", true);
    }
    private static void SetDetails(this BusinessNeed businessNeed, BusinessNeedDetails details)
    {
        ProductCategoryRules.RequireId(details.ProductCategoryId);
        businessNeed.ProductCategoryId = details.ProductCategoryId;
        businessNeed.Title = details.Title.Trim();
        businessNeed.Description = details.Description.Trim();
        businessNeed.NeedType = DomainEnum.TryParse<NeedType>(details.NeedType, out var needType) ? needType : throw new BusinessNeedRuleViolation("INVALID_BUSINESS_NEED");
        var trade = (details.Trade ?? new()).Normalize();
        if (trade.MinOrderQuantity.HasValue && needType != NeedType.SELL) throw new BusinessNeedRuleViolation("INVALID_NEED_MIN_ORDER");
        businessNeed.PriceBasis = trade.PriceBasis; businessNeed.Price = trade.Price;
        businessNeed.Quantity = trade.Quantity; businessNeed.UnitId = trade.UnitId; businessNeed.Location = trade.Location;
        businessNeed.RequiredFrom = trade.RequiredFrom; businessNeed.RequiredUntil = trade.RequiredUntil;
        businessNeed.Specification = trade.Specification; businessNeed.MinOrderQuantity = trade.MinOrderQuantity;
        businessNeed.PackContentQuantity = trade.PackContentQuantity; businessNeed.PackContentUnitId = trade.PackContentUnitId;
    }
    private static void ReplaceScopes(this BusinessNeed businessNeed, Guid[] desired, DateTimeOffset now)
    {
        businessNeed.Scopes.RemoveAll(x => !desired.Contains(x.TenantId));
        foreach (var tenant in desired)
            if (!businessNeed.Scopes.Any(x => x.TenantId == tenant))
                businessNeed.Scopes.Add(new BusinessNeedScope { BusinessNeedId = businessNeed.BusinessNeedId, TenantId = tenant, AddedAt = now.ToUniversalTime() });
    }
    private static void RecordFirstActivation(this BusinessNeed businessNeed, DateTimeOffset now)
    {
        if (businessNeed.Status == BusinessNeedStatus.ACTIVE)
            businessNeed.PublishedAt ??= now.ToUniversalTime();
    }
    private static void Touch(this BusinessNeed businessNeed, DateTimeOffset now) { businessNeed.UpdatedAt = now.ToUniversalTime(); businessNeed.Version++; }
}
