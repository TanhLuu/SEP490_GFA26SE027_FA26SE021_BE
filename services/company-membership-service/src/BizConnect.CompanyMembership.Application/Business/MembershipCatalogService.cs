using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipCatalogService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation)
{
    private async Task<MembershipTier> TierAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<MembershipTier>(x => x.TenantId == tenantId && x.TierId == id, ct)
            ?? throw new BusinessException(404, "TIER_NOT_FOUND");
    }
    private async Task<MembershipRequirement> RequirementAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<MembershipRequirement>(x => x.TenantId == tenantId && x.MembershipRequirementId == id, ct)
            ?? throw new BusinessException(404, "REQUIREMENT_NOT_FOUND");
    }
    public async Task<MembershipPage<MembershipTier>> TiersAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct); Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        return await store.TiersAsync(tenantId, status, page, size, ct);
    }
    public Task<MembershipTier> GetTierAsync(Guid tenantId, Guid id, CancellationToken ct) => TierAsync(tenantId, id, ct);
    public Task<MembershipTier> WriteTierAsync(Guid tenantId, Guid? id, TierInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        await actor.AssociationAsync(tenantId, ct);
        var now = clock.GetUtcNow();
        var tier = id is null ? new MembershipTier { TierId = Guid.NewGuid(), TenantId = tenantId, Status = ActiveStatus.ACTIVE, CreatedAt = now }
            : await TierAsync(tenantId, id.Value, ct);
        tier.Code = input.Code; tier.Name = input.Name; tier.Description = input.Description; tier.UpdatedAt = now;
        if (id is null) store.Add(tier);
        await store.SaveAsync(ct); return tier;
    }, ct);
    public Task<MembershipTier> SetTierActiveAsync(Guid tenantId, Guid id, bool active, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var tier = await TierAsync(tenantId, id, ct);
        tier.Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE; tier.UpdatedAt = clock.GetUtcNow();
        await store.SaveAsync(ct); return tier;
    }, ct);
    public async Task<IReadOnlyList<MembershipTierBenefit>> BenefitsAsync(Guid tenantId, Guid tierId, CancellationToken ct)
    {
        await TierAsync(tenantId, tierId, ct);
        return (await store.ListAsync<MembershipTierBenefit>(x => x.TierId == tierId, ct)).OrderBy(x => x.SortOrder).ThenBy(x => x.TierBenefitId).ToArray();
    }
    public Task<MembershipTierBenefit> WriteBenefitAsync(Guid tenantId, Guid tierId, Guid? id, BenefitInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        await TierAsync(tenantId, tierId, ct);
        var benefit = id is null ? new MembershipTierBenefit { TierBenefitId = Guid.NewGuid(), TierId = tierId }
            : await store.FindAsync<MembershipTierBenefit>(x => x.TierId == tierId && x.TierBenefitId == id, ct)
                ?? throw new BusinessException(404, "BENEFIT_NOT_FOUND");
        // Descriptive metadata only, never an IAM permission or entitlement.
        benefit.BenefitName = input.BenefitName; benefit.Description = input.Description; benefit.SortOrder = input.SortOrder;
        if (id is null) store.Add(benefit);
        await store.SaveAsync(ct); return benefit;
    }, ct);
    public Task<bool> RemoveBenefitAsync(Guid tenantId, Guid tierId, Guid id, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        await TierAsync(tenantId, tierId, ct);
        var benefit = await store.FindAsync<MembershipTierBenefit>(x => x.TierId == tierId && x.TierBenefitId == id, ct)
            ?? throw new BusinessException(404, "BENEFIT_NOT_FOUND");
        store.Remove(benefit); await store.SaveAsync(ct); return true;
    }, ct);
    public async Task<MembershipPage<MembershipRequirement>> RequirementsAsync(Guid tenantId, ActiveStatus? status, int page, int size, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct); Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        return await store.RequirementsAsync(tenantId, status, page, size, ct);
    }
    public Task<MembershipRequirement> GetRequirementAsync(Guid tenantId, Guid id, CancellationToken ct) => RequirementAsync(tenantId, id, ct);
    public Task<MembershipRequirement> WriteRequirementAsync(Guid tenantId, Guid? id, RequirementInput input, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        await actor.AssociationAsync(tenantId, ct);
        var now = clock.GetUtcNow();
        var requirement = id is null ? new MembershipRequirement { MembershipRequirementId = Guid.NewGuid(), TenantId = tenantId, Status = ActiveStatus.ACTIVE, CreatedAt = now }
            : await RequirementAsync(tenantId, id.Value, ct);
        if (id is not null) Rules.Version(requirement.Version, input.Version);
        requirement.Code = input.Code; requirement.Name = input.Name; requirement.Description = input.Description;
        requirement.RequirementType = input.RequirementType!.Value; requirement.IsRequired = input.IsRequired;
        requirement.SortOrder = input.SortOrder; requirement.UpdatedAt = now;
        if (id is null) store.Add(requirement); else store.Touch(requirement);
        await store.SaveAsync(ct); return requirement;
    }, ct);
    public Task<MembershipRequirement> SetRequirementActiveAsync(Guid tenantId, Guid id, VersionCommand input, bool active, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        var requirement = await RequirementAsync(tenantId, id, ct);
        Rules.Version(requirement.Version, input.Version);
        requirement.Status = active ? ActiveStatus.ACTIVE : ActiveStatus.INACTIVE; requirement.UpdatedAt = clock.GetUtcNow();
        store.Touch(requirement); await store.SaveAsync(ct); return requirement;
    }, ct);
    public Task<MembershipOptions> OptionsAsync(Guid companyId, Guid tenantId, CancellationToken ct) => store.TransactionAsync(async () =>
    {
        await actor.OwnerAsync(companyId, ct);
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "COMPANY_NOT_ACTIVE");
        var state = await MembershipRules.TenantAsync(tenantValidation, tenantId, ct);
        var tiers = (await store.ListAsync<MembershipTier>(x => x.TenantId == tenantId && x.Status == ActiveStatus.ACTIVE, ct)).OrderBy(x => x.Code).ToArray();
        var tierIds = tiers.Select(x => x.TierId).ToArray();
        var benefits = (await store.ListAsync<MembershipTierBenefit>(x => tierIds.Contains(x.TierId), ct)).OrderBy(x => x.SortOrder).ThenBy(x => x.TierBenefitId).ToArray();
        var requirements = (await store.ListAsync<MembershipRequirement>(x => x.TenantId == tenantId && x.Status == ActiveStatus.ACTIVE, ct)).OrderBy(x => x.SortOrder).ThenBy(x => x.Code).ToArray();
        // Missing authoritative Billing data is not a zero fee or a FREE tier.
        return new MembershipOptions(tiers, benefits, requirements, "NOT_YET_INTEGRATED", state.ToString());
    }, ct);
}
