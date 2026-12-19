using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>Reads the authorized association roster from Company.</summary>
public sealed class CompanyEngagementMembers(OwnerProjectionSync owners, EngagementRosterCache? cache = null) : IEngagementTenantMembers
{
    public Task<IReadOnlyList<EngagementMember>> InTenantAsync(Guid tenant,CancellationToken ct) =>
        cache is null ? ReadAsync(tenant,ct) : cache.GetAsync(tenant,()=>ReadAsync(tenant,ct));

    private async Task<IReadOnlyList<EngagementMember>> ReadAsync(Guid tenant,CancellationToken ct)
    {
        var result=new List<EngagementMember>();var cursors=new HashSet<Guid>();Guid? after=null;
        do {
            var path=$"api/internal/insights/engagement-members?tenantId={tenant:D}&size=500"+(after is {} cursor?$"&after={cursor:D}":"");
            var page=await owners.GetAsync<EngagementMemberPage>("company-membership-service",tenant,path,Guid.NewGuid(),ct);
            ReportingRules.Require(page.Items.Count<=500 && page.Items.All(x=>x.TenantId==tenant&&x.CompanyId!=Guid.Empty&&x.MembershipId!=Guid.Empty)
                && (page.Next is null||page.Next!=Guid.Empty&&cursors.Add(page.Next.Value)),"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
            result.AddRange(page.Items);after=page.Next;
            ReportingRules.Require(result.Count<=10000,"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
        }while(after is not null);
        ReportingRules.Require(result.Select(x=>x.CompanyId).Distinct().Count()==result.Count,"SOURCE_CONTRACT_INVALID",InsightsFailureKind.Unavailable);
        return result;
    }
}
