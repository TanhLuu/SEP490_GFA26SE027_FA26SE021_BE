using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community.Queries;

public sealed record ParticipantDirectoryRequest(IReadOnlyList<Guid>? MembershipIds = null, IReadOnlyList<Guid>? CompanyIds = null);
public sealed record ParticipantCompany(Guid? MembershipId, Guid CompanyId, string CompanyName);
public sealed record ParticipantName(Guid? MembershipId, Guid CompanyId, string CompanyName, Guid? AccountId, string? AccountName);
public interface ICommunityParticipantDirectory
{
    Task<IReadOnlyList<ParticipantCompany>> ReadAsync(Guid tenant, ParticipantDirectoryRequest request, CancellationToken ct);
}
public sealed record CommunityParticipantNamesQuery(Guid TenantId, ParticipantDirectoryRequest Request) : IQuery<IReadOnlyList<ParticipantName>>;
public sealed class CommunityParticipantNamesQueryHandler(ICommunityParticipantDirectory directory, ICompanyOwnerLookup owners)
    : IRequestHandler<CommunityParticipantNamesQuery, IReadOnlyList<ParticipantName>>
{
    public async Task<IReadOnlyList<ParticipantName>> Handle(CommunityParticipantNamesQuery query, CancellationToken ct)
    {
        var companies = await directory.ReadAsync(query.TenantId, query.Request, ct);
        if (companies.Count == 0) return [];
        var accounts = await owners.LookupAsync(query.TenantId, companies.Select(c => c.CompanyId).Distinct().ToArray(), ct);
        return companies.Select(c => {
            var owner = accounts.SingleOrDefault(a => a.CompanyId == c.CompanyId);
            return new ParticipantName(c.MembershipId, c.CompanyId, c.CompanyName, owner?.AccountId, owner?.DisplayName);
        }).ToArray();
    }
}
