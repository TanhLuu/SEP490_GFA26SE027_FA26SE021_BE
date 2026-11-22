using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.DismissNeedRecommendation;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.MarkNeedRecommendationsSeen;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RestoreNeedRecommendation;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNeedRecommendationsOverview;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Queries.GetNewRecommendationsCount;
using BizConnect.B2BNetworking.Application.Features.Matching.Commands.ExplainRecommendation;
using BizConnect.B2BNetworking.Application.Features.Matching.Commands.GenerateNeedRecommendations;
using BizConnect.B2BNetworking.Application.Features.Directory;
using System.Text.Json.Serialization;
using BizConnect.B2BNetworking.Application.Features.Matching;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.B2BNetworking.API.Controllers;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NeedRecommendationsInput(Guid TenantId, int? TopK = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SeenRecommendationsInput(Guid TenantId, IReadOnlyList<Guid> CompanyIds);
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record ExplanationInput(Guid TenantId, Guid ClientRequestId);
[ApiController, Authorize]
public sealed class MatchingController(ISender sender) : ControllerBase
{
    [HttpPost("api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/explanation")]
    public Task<RecommendationExplanationView> ExplainNeed(Guid companyId, Guid businessNeedId, Guid recommendedCompanyId, ExplanationInput input, CancellationToken ct) =>
        sender.Send(new ExplainRecommendationCommand(input.TenantId, companyId, businessNeedId, recommendedCompanyId, input.ClientRequestId), ct);
    // Recompute now (also stores the list). The stored list is otherwise kept current in the background.
    [HttpPost("api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations")]
    public Task<RecommendationsView> Need(Guid companyId, Guid businessNeedId, NeedRecommendationsInput input, CancellationToken ct) =>
        sender.Send(new GenerateNeedRecommendationsCommand(companyId, businessNeedId, input.TenantId, input.TopK), ct);

    // Stored lists: no AI call; recommended companies are re-checked against current eligibility.
    [HttpGet("api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations")]
    public Task<StoredRecommendationsView> StoredNeed(Guid companyId, Guid businessNeedId, [FromQuery] Guid tenantId,
        [FromQuery] int? topK, CancellationToken ct) =>
        sender.Send(new GetNeedRecommendationsQuery(companyId, businessNeedId, tenantId, topK), ct);
    /// <summary>"AI suggestions" overview: the company's active needs in the association with their top suggestions.</summary>
    [HttpGet("api/companies/{companyId:guid}/b2b/recommendations")]
    public Task<PagedResult<NeedRecommendationsSummary>> Overview(Guid companyId, [FromQuery] Guid tenantId, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10, [FromQuery] int perNeed = 3, CancellationToken ct = default) =>
        sender.Send(new GetNeedRecommendationsOverviewQuery(companyId, tenantId, page, pageSize, perNeed), ct);

    /// <summary>In-app notification badge: unseen recommended partners across the company's needs in the association.</summary>
    [HttpGet("api/companies/{companyId:guid}/b2b/recommendations/new-count")]
    public Task<NewRecommendationsCountView> NewCount(Guid companyId, [FromQuery] Guid tenantId, CancellationToken ct) =>
        sender.Send(new GetNewRecommendationsCountQuery(companyId, tenantId), ct);
    [HttpPost("api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/seen")]
    public async Task<IActionResult> Seen(Guid companyId, Guid businessNeedId, SeenRecommendationsInput input, CancellationToken ct)
    {
        await sender.Send(new MarkNeedRecommendationsSeenCommand(companyId, businessNeedId, input.TenantId, input.CompanyIds), ct);
        return NoContent();
    }

    [HttpPut("api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal")]
    public async Task<IActionResult> Dismiss(Guid companyId, Guid businessNeedId, Guid recommendedCompanyId, CancellationToken ct)
    {
        await sender.Send(new DismissNeedRecommendationCommand(companyId, businessNeedId, recommendedCompanyId), ct);
        return NoContent();
    }
    [HttpDelete("api/companies/{companyId:guid}/b2b/needs/{businessNeedId:guid}/recommendations/{recommendedCompanyId:guid}/dismissal")]
    public async Task<IActionResult> Restore(Guid companyId, Guid businessNeedId, Guid recommendedCompanyId, CancellationToken ct)
    {
        await sender.Send(new RestoreNeedRecommendationCommand(companyId, businessNeedId, recommendedCompanyId), ct);
        return NoContent();
    }
}
