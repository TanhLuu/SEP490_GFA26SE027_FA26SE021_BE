using MediatR;
namespace BizConnect.CompanyMembership.Application.Features.B2B;
public sealed record B2BIndustry(Guid IndustryId, string IndustryName, bool IsPrimary);
public sealed record B2BCapability(Guid CapabilityId, string Name, string Description, string VisibilityLevel, string Status);
public sealed record B2BMembership(Guid MembershipId, Guid TenantId, Guid? PackageId, string Status, long SourceVersion, DateTimeOffset UpdatedAt);
public sealed record B2BCompanySnapshot(Guid CompanyId, string DisplayName, string? Description, string? LogoObjectKey,
    string ProfileVisibility, string Status, long SourceVersion, DateTimeOffset UpdatedAt,
    IReadOnlyList<B2BIndustry> Industries, IReadOnlyList<B2BCapability> Capabilities, IReadOnlyList<B2BMembership> Memberships);
public interface IB2BSnapshotReader
{
    Task<B2BCompanySnapshot> ReadAsync(Guid company, CancellationToken ct);
    Task<IReadOnlyList<B2BCompanySnapshot>> PageAsync(Guid? after, int size, CancellationToken ct);
}
public sealed record GetB2BCompanySnapshotQuery(Guid CompanyId) : IRequest<B2BCompanySnapshot>;
public sealed record GetB2BCompanyPageQuery(Guid? After, int Size) : IRequest<IReadOnlyList<B2BCompanySnapshot>>;
public sealed class B2BSnapshotHandler(IB2BSnapshotReader reader) : IRequestHandler<GetB2BCompanySnapshotQuery, B2BCompanySnapshot>, IRequestHandler<GetB2BCompanyPageQuery, IReadOnlyList<B2BCompanySnapshot>>
{
    public Task<B2BCompanySnapshot> Handle(GetB2BCompanySnapshotQuery r, CancellationToken ct) => reader.ReadAsync(r.CompanyId, ct);
    public Task<IReadOnlyList<B2BCompanySnapshot>> Handle(GetB2BCompanyPageQuery r, CancellationToken ct) => reader.PageAsync(r.After, r.Size, ct);
}
