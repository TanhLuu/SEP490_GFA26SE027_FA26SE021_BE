using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightEvidence;
using BizConnect.Contracts.Insights.V1;
using BizConnect.Insights;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.B2BNetworking.API.GrpcServices;

[Authorize(AuthenticationSchemes = "InsightsRead")]
public sealed class GrpcInsightsSyncService(ISender mediator) : InsightsSyncService.InsightsSyncServiceBase
{
    private static readonly string[] Channels = ["connection-history", "meeting-history", "admin-history"];

    public override async Task<GetEvidencePageResponse> GetEvidencePage(GetEvidencePageRequest request, ServerCallContext context)
    {
        Guid? tenantId = InsightEvidenceRequests.ParseTenantId(request.TenantId, InsightIdParsing.Lenient);
        // Only the administrative history has platform-scope rows (catalogue changes).
        InsightEvidenceRequests.RequireEvidenceScope(context, tenantId, request.Channel, InsightEvidenceScopeRule.PlatformOnlyForAdminHistory);

        Guid? after = InsightEvidenceRequests.ParseCursor(request.After, InsightIdParsing.Lenient);
        int size = InsightEvidenceRequests.ValidateEvidencePage(request.HasSize, request.Size, request.Channel, Channels);

        var page = await mediator.Send(new GetInsightEvidenceQuery(tenantId, request.Channel, after, size), context.CancellationToken);
        var response = new GetEvidencePageResponse
        {
            Next = InsightProto.NextCursor(page.Next)
        };

        foreach (var item in page.Items)
        {
            response.Items.Add(InsightProto.ToEvidenceItem(item.EventId, item.Producer, item.EventType, item.PayloadVersion,
                item.TenantId, item.Category, item.Action, item.ResourceType, item.ResourceId, item.Result, item.ActorId,
                item.CorrelationId, item.OccurredAt));
        }

        return response;
    }
}
