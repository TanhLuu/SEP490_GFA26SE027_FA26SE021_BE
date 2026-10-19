using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipCatalogService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation,
    MembershipPromotionService promotions)
{
    private async Task<MembershipPackage> PackageAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        var package = await store.FindAsync<MembershipPackage>(x => x.TenantId == tenantId && x.PackageId == id, ct)
            ?? throw new BusinessException(404, "PACKAGE_NOT_FOUND");
        await HydrateAsync([package], ct); return package;
    }
    public async Task<MembershipPage<MembershipPackage>> PackagesAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct); Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        var result = await store.PackagesAsync(tenantId, status, page, size, ct);
        await HydrateAsync(result.Items, ct); return result;
    }
    public Task<MembershipPackage> GetPackageAsync(Guid tenantId, Guid id, CancellationToken ct) => PackageAsync(tenantId, id, ct);
    public Task<MembershipPackage> WritePackageAsync(Guid tenantId, Guid? id, PackageInput input, CancellationToken ct) => store.SerializedAsync(tenantId, async () =>
    {
        await actor.AssociationAsync(tenantId, ct);
        Rules.Require(!string.IsNullOrWhiteSpace(input.Code) && input.Code.Length <= 80 && !input.Code.Any(char.IsControl) &&
            !string.IsNullOrWhiteSpace(input.Name) && input.Name.Length <= 150 && !input.Name.Any(char.IsControl) &&
            (input.Description is null || input.Description.Length <= 4000 && !input.Description.Any(c => char.IsControl(c) && c is not ('\r' or '\n' or '\t'))), 400, "INVALID_PACKAGE_DETAILS");
        var now = clock.GetUtcNow();
        var package = id is null ? new MembershipPackage { PackageId = Guid.NewGuid(), TenantId = tenantId, Status = ActiveStatus.ACTIVE, CreatedAt = now }
            : await PackageAsync(tenantId, id.Value, ct);
        Rules.Require(input.Price > 0 && input.Price <= 9999999999999999m && decimal.Round(input.Price, 2) == input.Price, 400, "INVALID_PACKAGE_PRICE");
        Rules.Require(input.BillingCycle is "MONTHLY" or "YEARLY", 400, "INVALID_PACKAGE_CYCLE");
        Rules.Require(PromotionRules.Payable(input.Price), 400, "PACKAGE_PRICE_OUT_OF_RANGE");
        Rules.Require(package.BillingCycle is null || package.BillingCycle == input.BillingCycle, 409, "PACKAGE_CYCLE_IMMUTABLE");
        if (id is not null)
        {
            // A fixed-amount promotion that is running or scheduled must still leave something to pay.
            var open = await store.ListAsync<MembershipPackagePromotion>(x => x.PackageId == package.PackageId &&
                x.EndedAt == null && x.EndsAt > now, ct);
            Rules.Require(open.Where(x => x.DiscountType == PromotionDiscountType.AMOUNT).All(x => x.DiscountValue < input.Price),
                409, "PROMOTION_DISCOUNT_EXCEEDS_PRICE");
            // A running or scheduled promotion must still leave a payable amount PayOS accepts at the new price.
            Rules.Require(open.All(x => PromotionRules.Payable(input.Price - PromotionRules.Discount(x, input.Price))),
                400, "PROMOTION_PRICE_OUT_OF_RANGE");
        }
        package.Price = input.Price; package.BillingCycle = input.BillingCycle;
        package.CurrentVersion++;
        var offer = new MembershipPackageVersion { PackageVersionId = Guid.NewGuid(), PackageId = package.PackageId,
            Version = package.CurrentVersion, Name = input.Name, Description = input.Description,
            Price = input.Price, BillingCycle = input.BillingCycle, CreatedAt = now };
        var previousVersion = package.CurrentVersionId;
        var definitions = await store.ListAsync<MembershipBenefitDefinition>(_ => true, ct);
        var supplied = input.BenefitLimits;
        Rules.Require(supplied is null || supplied.All(x => x is not null), 400, "INVALID_PACKAGE_BENEFIT");
        Rules.Require(supplied is null || supplied.Select(x => x.BenefitCode).Distinct().Count() == supplied.Count,
            400, "DUPLICATE_PACKAGE_BENEFIT");
        var inherited = previousVersion is { } previous
            ? await store.ListAsync<MembershipPackageVersionBenefit>(x => x.PackageVersionId == previous, ct) : [];
        // A benefit SA no longer offers (INACTIVE) is frozen: a new package version keeps exactly what the previous
        // version had (or the catalog default), so associations neither add it nor silently change members' access.
        bool Frozen(MembershipBenefitDefinition d) => d.Status != ActiveStatus.ACTIVE;
        (bool Included, long? Limit) Kept(MembershipBenefitDefinition d) =>
            inherited.SingleOrDefault(x => x.BenefitCode == d.Code) is { } kept ? (kept.Included, kept.LimitValue)
                : (d.DefaultWhenUnset == BenefitDefaultWhenUnset.UNLIMITED, null);
        if (supplied is not null)
            foreach (var item in supplied)
            {
                var definition = definitions.SingleOrDefault(x => x.Code == item.BenefitCode);
                Rules.Require(definition is not null && item.LimitValue is null or >= 0, 400, "INVALID_PACKAGE_BENEFIT");
                Rules.Require(!Frozen(definition!) || (item.Included, item.LimitValue) == Kept(definition!),
                    409, "PACKAGE_BENEFIT_NOT_OFFERED");
            }
        var limits = definitions.Select(d =>
        {
            var selected = Frozen(d) ? null : supplied?.SingleOrDefault(x => x.BenefitCode == d.Code);
            var old = supplied is null || Frozen(d) ? inherited.SingleOrDefault(x => x.BenefitCode == d.Code) : null;
            return new MembershipPackageVersionBenefit { PackageVersionId = offer.PackageVersionId, BenefitCode = d.Code,
                Included = selected?.Included ?? old?.Included ?? d.DefaultWhenUnset == BenefitDefaultWhenUnset.UNLIMITED,
                LimitValue = selected?.LimitValue ?? (selected is null ? old?.LimitValue : null),
                MeasureKind = old?.MeasureKind ?? d.MeasureKind, ResetPeriod = old?.ResetPeriod ?? d.ResetPeriod };
        }).ToArray();
        foreach (var item in limits) store.Add(item);
        offer.BenefitLimits = limits; package.BenefitLimits = limits;
        package.CurrentVersionId = offer.PackageVersionId; store.Add(offer);
        package.Code = input.Code; package.Name = input.Name; package.Description = input.Description; package.UpdatedAt = now;
        if (id is null) store.Add(package);
        await store.SaveAsync(ct); return package;
    }, ct);
    public Task<MembershipPackage> SetPackageActiveAsync(Guid tenantId, Guid id, bool active, CancellationToken ct) => store.SerializedAsync(tenantId, async () =>
    {
        var package = await PackageAsync(tenantId, id, ct);
        package.Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE; package.UpdatedAt = clock.GetUtcNow();
        await store.SaveAsync(ct); return package;
    }, ct);
    public Task<MembershipOptions> OptionsAsync(Guid companyId, Guid tenantId, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        await actor.OwnerAsync(companyId, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        await ApprovedBusinessProfile.RequireAsync(store, companyId, ct);
        var state = await MembershipRules.TenantAsync(tenantValidation, tenantId, ct);
        var packages = (await store.ListAsync<MembershipPackage>(x => x.TenantId == tenantId && x.Status == ActiveStatus.ACTIVE && x.CurrentVersionId != null, ct)).OrderBy(x => x.Code).ToArray();
        await HydrateAsync(packages, ct);
        // Missing authoritative Billing data is not a zero fee or a FREE package.
        return new MembershipOptions(packages, "PACKAGE_VERSION_PRICE", state.ToString());
    }, ct);
    private async Task HydrateAsync(IReadOnlyList<MembershipPackage> packages, CancellationToken ct)
    {
        var ids = packages.Where(x => x.CurrentVersionId != null).Select(x => x.CurrentVersionId!.Value).ToArray();
        if (ids.Length == 0) return;
        var limits = await store.ListAsync<MembershipPackageVersionBenefit>(x => ids.Contains(x.PackageVersionId), ct);
        foreach (var package in packages)
            package.BenefitLimits = limits.Where(x => x.PackageVersionId == package.CurrentVersionId).ToArray();
        await promotions.HydrateAsync(packages, ct);
    }
}
