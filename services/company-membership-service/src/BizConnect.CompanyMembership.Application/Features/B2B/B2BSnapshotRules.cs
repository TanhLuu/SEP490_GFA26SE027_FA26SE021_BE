using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.B2B;
public static class B2BSnapshotRules
{
    public static IReadOnlyList<B2BCompanySnapshot> Project(B2BSnapshotBatch batch)
    {
        if (batch.Industries.Count > 10000 || batch.Memberships.Count > 100000)
            throw new BusinessException(503, "B2B_SNAPSHOT_TOO_LARGE");
        var industries = batch.Industries.ToLookup(x => x.CompanyId);
        var memberships = batch.Memberships.ToLookup(x => x.CompanyId);
        var result = batch.Companies.Select(c =>
        {
            var i = industries[c.CompanyId].Select(x => x.Item).ToArray();
            // The expiry worker persists status and increments Version together. Never publish
            // changing clock-derived content under the same projection source version.
            var members = memberships[c.CompanyId].Select(x => new B2BMembership(x.MembershipId, x.TenantId, x.PackageId, x.Status.ToString(), x.Version, x.UpdatedAt, batch.LastCancellations?.GetValueOrDefault(x.MembershipId))).ToArray();
            if (i.Length > 100 || members.Length > 1000)
                throw new BusinessException(503, "B2B_SNAPSHOT_TOO_LARGE");
            return new B2BCompanySnapshot(c.CompanyId, c.DisplayName, c.Description, c.LogoObjectKey, c.Status.ToString(), c.Version, c.UpdatedAt, i, members);
        }).ToArray();
        return result;
    }
}
