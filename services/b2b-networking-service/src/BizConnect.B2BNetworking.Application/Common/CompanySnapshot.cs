using MediatR;

namespace BizConnect.B2BNetworking.Application.Common;

public sealed record CompanySnapshot(Guid CompanyId, string DisplayName, string? Description, string? LogoObjectKey,
     string Status, long SourceVersion, DateTimeOffset UpdatedAt,
    IReadOnlyList<CompanySnapshotIndustry> Industries, IReadOnlyList<CompanySnapshotMembership> Memberships);
