using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;
public interface ICommunityLookupReader
{
    Task<TargetValidationResult> ValidateAsync(Guid tenant, IReadOnlyList<TypedTarget> targets, CancellationToken ct);
    Task<T> ContextAsync<T>(Guid tenant, Guid company, Func<bool, BizConnect.CompanyMembership.Domain.Entities.Membership?, T> project, CancellationToken ct);
    Task<T> EligibilityAsync<T>(Guid tenant, Func<Guid[], T> select, CancellationToken ct);
    /// <summary>ACTIVE member companies of the tenant (paid term not ended), ordered by Company id.</summary>
    Task<IReadOnlyList<Guid>> ActiveMemberCompaniesAsync(Guid tenant, int skip, int take, CancellationToken ct, IReadOnlyList<Guid>? packageIds = null);
}
