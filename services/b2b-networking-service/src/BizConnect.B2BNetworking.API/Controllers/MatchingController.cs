using System.Text.Json.Serialization;
using BizConnect.B2BNetworking.Application.Matching;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.B2BNetworking.API.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NeedRecommendationsInput(Guid TenantId, int? TopK = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OpportunityRecommendationsInput(int? TopK = null);
[ApiController, Authorize]
public sealed class MatchingController(ISender sender) : ControllerBase
{
    [HttpPost("api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations")]
    public Task<RecommendationsView> Need(Guid companyId, Guid businessNeedId, NeedRecommendationsInput input, CancellationToken ct) =>
        sender.Send(new GenerateNeedRecommendationsCommand(companyId, businessNeedId, input.TenantId, input.TopK), ct);
    [HttpPost("api/tenants/{tenantId:guid}/b2b/opportunities/{opportunityId:guid}/recommendations")]
    public Task<RecommendationsView> Opportunity(Guid tenantId, Guid opportunityId, OpportunityRecommendationsInput input, CancellationToken ct) =>
        sender.Send(new GenerateOpportunityRecommendationsCommand(tenantId, opportunityId, input.TopK), ct);
}

