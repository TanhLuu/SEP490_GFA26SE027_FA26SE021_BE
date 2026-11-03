using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.Application.Features.B2B;
public sealed record B2BIndustryLink(Guid CompanyId, B2BIndustry Item);
public sealed record B2BSnapshotBatch(IReadOnlyList<BizConnect.CompanyMembership.Domain.Entities.Company> Companies, IReadOnlyList<B2BIndustryLink> Industries, IReadOnlyList<BizConnect.CompanyMembership.Domain.Entities.Membership> Memberships);
public interface IB2BSnapshotStore
{
    Task<T> ReadAsync<T>(Guid? companyId, Guid? after, int? size, Func<B2BSnapshotBatch, T> select, CancellationToken ct);
}
