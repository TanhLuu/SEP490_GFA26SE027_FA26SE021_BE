using BizConnect.PlatformTenant.Application.Features.Insights.Queries.ReadInsightEvidence;

using BizConnect.Contracts.Insights.V1;
using BizConnect.Insights;

using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.PlatformTenant.API.GrpcServices;
[Authorize(AuthenticationSchemes = "InsightsRead")]
public sealed class GrpcInsightsSyncService(ISender mediator) : InsightsSyncService.InsightsSyncServiceBase
{
    private static readonly string[] Channels = ["tenant-history", "admin-history"];

    public override async Task<GetEvidencePageResponse> GetEvidencePage(GetEvidencePageRequest request, ServerCallContext context)
    {
        Guid? tenantId = InsightEvidenceRequests.ParseTenantId(request.TenantId, InsightIdParsing.Lenient);
        InsightEvidenceRequests.RequireEvidenceScope(context, tenantId, request.Channel, InsightEvidenceScopeRule.PlatformAllowed);
        Guid? after = InsightEvidenceRequests.ParseCursor(request.After, InsightIdParsing.Lenient);
        int size = InsightEvidenceRequests.ValidateEvidencePage(request.HasSize, request.Size, request.Channel, Channels);

        var page = await mediator.Send(new ReadInsightEvidenceQuery(tenantId, request.Channel, after, size), context.CancellationToken);
        var response = new GetEvidencePageResponse
        {
            Next = InsightProto.NextCursor(page.Next)
        };
        foreach (var item in page.Items)
        {
            response.Items.Add(InsightProto.ToEvidenceItem(item.EventId, item.Producer, item.EventType, item.PayloadVersion,
                item.TenantId, item.Category, item.Action, item.ResourceType, item.ResourceId, item.Result, item.ActorId,
                item.CorrelationId, item.OccurredAt, item.IpAddress));
        }

        return response;
    }
}
