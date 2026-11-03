using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
public abstract class MembershipCatalogContext(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, MediatR.ISender promotions, IMembershipStore memberships, MediatR.ISender mediator, IPlatformMembershipQuota? platformQuota = null)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly IBusinessActor actor = actor;
    protected readonly TimeProvider clock = clock;
    protected readonly ITargetTenantValidation tenantValidation = tenantValidation;
    protected readonly MediatR.ISender promotions = promotions;
    protected readonly IMembershipStore memberships = memberships;
    protected readonly MediatR.ISender mediator = mediator;
    protected readonly IPlatformMembershipQuota? platformQuota = platformQuota;
    protected async Task<MembershipPackage> PackageAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        await actor.AssociationAsync(tenantId, ct);
        var package = await store.FindAsync<MembershipPackage>(x => x.TenantId == tenantId && x.PackageId == id, ct) ?? throw new BusinessException(404, "PACKAGE_NOT_FOUND");
        await HydrateAsync([package], ct);
        return package;
    }

    protected static void ApplyAllowances(MembershipPackage package, MembershipPackageVersion version)
    {
        package.AiQuestionsPerMonth = version.AiQuestionsPerMonth;
        package.ConnectionRequestsPerMonth = version.ConnectionRequestsPerMonth;
        package.MeetingRequestsPerMonth = version.MeetingRequestsPerMonth;
        package.MaxOpenBusinessNeeds = version.MaxOpenBusinessNeeds;
    }

    protected async Task HydrateAsync(IReadOnlyList<MembershipPackage> packages, CancellationToken ct)
    {
        var ids = packages.Where(x => x.CurrentVersionId != null).Select(x => x.CurrentVersionId!.Value).ToArray();
        if (ids.Length == 0)
            return;
        var versions = await store.ListAsync<MembershipPackageVersion>(x => ids.Contains(x.PackageVersionId), ct);
        foreach (var package in packages)
            if (versions.SingleOrDefault(x => x.PackageVersionId == package.CurrentVersionId)is { } version)
                ApplyAllowances(package, version);
        await promotions.Send(new BizConnect.CompanyMembership.Application.Features.MembershipPromotions.Commands.PromotionHydrate.PromotionHydrateCommand(packages), ct);
    }
}
