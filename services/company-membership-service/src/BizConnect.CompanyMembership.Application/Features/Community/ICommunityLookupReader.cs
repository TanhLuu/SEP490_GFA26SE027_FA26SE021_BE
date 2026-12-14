using MediatR;

using BizConnect.CompanyMembership.Domain.Entities;
namespace BizConnect.CompanyMembership.Application.Features.Community;
public interface ICommunityLookupReader
{
    Task<TargetValidationResult> ValidateAsync(Guid tenant, IReadOnlyList<TypedTarget> targets, CancellationToken ct);
    Task<T> ContextAsync<T>(Guid tenant, Guid company, Func<bool, BizConnect.CompanyMembership.Domain.Entities.Membership?, T> project, CancellationToken ct);
    Task<T> EligibilityAsync<T>(Guid tenant, Func<Guid[], T> select, CancellationToken ct);
    /// <summary>ACTIVE member companies of the tenant (paid term not ended), ordered by Company id; optionally only those whose
    /// membership ends within <paramref name="expiringWithinDays"/> days (open-ended memberships never match). With
    /// <paramref name="after"/>, only companies after that id.</summary>
    Task<IReadOnlyList<Guid>> ActiveMemberCompaniesAsync(Guid tenant, Guid? after, int skip, int take, CancellationToken ct, IReadOnlyList<Guid>? packageIds = null,
        int? expiringWithinDays = null);
}
