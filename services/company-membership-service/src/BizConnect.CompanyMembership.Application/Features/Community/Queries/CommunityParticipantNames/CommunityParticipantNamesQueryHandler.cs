using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Community;
using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.CommunityParticipantNames;
public sealed class CommunityParticipantNamesQueryHandler(ICommunityParticipantDirectory directory, ICompanyOwnerLookup owners) : IRequestHandler<CommunityParticipantNamesQuery, IReadOnlyList<ParticipantName>>
{
    public async Task<IReadOnlyList<ParticipantName>> Handle(CommunityParticipantNamesQuery query, CancellationToken ct)
    {
        var tenant = query.TenantId;
        var request = query.Request;
        var members = request.MembershipIds?.Distinct().ToArray() ?? [];
        var requestedCompanies = request.CompanyIds?.Distinct().ToArray() ?? [];
        Rules.Require(tenant != Guid.Empty && members.Length + requestedCompanies.Length is> 0 and <= 100 && !members.Contains(Guid.Empty) && !requestedCompanies.Contains(Guid.Empty), 400, "INVALID_COMMUNITY_DIRECTORY_REQUEST");
        var companies = await directory.ReadAsync(query.TenantId, query.Request, ct);
        if (companies.Count == 0)
            return[];
        var accounts = await owners.LookupAsync(query.TenantId, companies.Select(c => c.CompanyId).Distinct().ToArray(), ct);
        return companies.Select(c =>
        {
            var owner = accounts.SingleOrDefault(a => a.CompanyId == c.CompanyId);
            return new ParticipantName(c.MembershipId, c.CompanyId, c.CompanyName, owner?.AccountId, owner?.DisplayName);
        }).ToArray();
    }
}
