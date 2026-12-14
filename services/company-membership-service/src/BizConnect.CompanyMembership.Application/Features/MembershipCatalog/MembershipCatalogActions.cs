using BizConnect.CompanyMembership.Application.Features.MembershipPromotions;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipQuota;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
public sealed class MembershipCatalogActions(MembershipPromotionActions membershipPromotionActions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IMembershipStore memberships, IPlatformMembershipQuota? platformQuota = null)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    private readonly ITargetTenantValidation tenantValidation = tenantValidation;
    private readonly IMembershipStore memberships = memberships;
    private readonly IPlatformMembershipQuota? platformQuota = platformQuota;
    public async Task<MembershipPackage> PackageAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        var package = await store.FindAsync<MembershipPackage>(x => x.TenantId == tenantId && x.PackageId == id, ct) ?? throw new BusinessException(404, "PACKAGE_NOT_FOUND");
        await HydrateAsync([package], ct);
        return package;
    }

    public static void ApplyAllowances(MembershipPackage package, MembershipPackageVersion version)
    {
        package.AiQuestionsPerMonth = version.AiQuestionsPerMonth;
        package.ConnectionRequestsPerMonth = version.ConnectionRequestsPerMonth;
        package.MeetingRequestsPerMonth = version.MeetingRequestsPerMonth;
        package.MaxOpenBusinessNeeds = version.MaxOpenBusinessNeeds;
    }

    /// <param name="membershipId">The viewing member, so a promotion it already used is not offered again.</param>
    public async Task HydrateAsync(IReadOnlyList<MembershipPackage> packages, CancellationToken ct, Guid? membershipId = null)
    {
        var ids = packages.Where(x => x.CurrentVersionId != null).Select(x => x.CurrentVersionId!.Value).ToArray();
        if (ids.Length == 0)
            return;
        var versions = await store.ListAsync<MembershipPackageVersion>(x => ids.Contains(x.PackageVersionId), ct);
        foreach (var package in packages)
            if (versions.SingleOrDefault(x => x.PackageVersionId == package.CurrentVersionId)is { } version)
                ApplyAllowances(package, version);
        await membershipPromotionActions.PromotionHydrateAsync(packages, ct, membershipId);
    }
}
