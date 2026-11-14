using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightSnapshot;
using BizConnect.B2BNetworking.Application.Features.Insights.Queries.GetInsightEvidence;
using System.Globalization;
using BizConnect.Contracts.Insights.V1;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.B2BNetworking.API.GrpcServices;

[Authorize(AuthenticationSchemes = "InsightsRead")]
public sealed class GrpcInsightsSyncService(ISender mediator) : InsightsSyncService.InsightsSyncServiceBase
{
    private static bool ValidateScope(ServerCallContext context, Guid? tenantId)
    {
        var user = context.GetHttpContext().User;
        var claimVal = user.FindFirst("insights.read.tenant")?.Value;
        var expectedVal = tenantId?.ToString("D") ?? "PLATFORM";
        return claimVal == expectedVal;
    }

    public override async Task<GetDailySnapshotsResponse> GetDailySnapshots(GetDailySnapshotsRequest request, ServerCallContext context)
    {
        Guid? tenantId = string.IsNullOrWhiteSpace(request.TenantId) || request.TenantId == "PLATFORM"
            ? null
            : Guid.Parse(request.TenantId);

        if (!ValidateScope(context, tenantId) || tenantId is null || tenantId == Guid.Empty)
            throw new RpcException(new Status(StatusCode.PermissionDenied, "FORBIDDEN_SCOPE"));

        if (!DateTimeOffset.TryParse(request.Start, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var start) ||
            !DateTimeOffset.TryParse(request.End, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var end))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_PERIOD"));
        }

        if (start.Offset != TimeSpan.Zero || end.Offset != TimeSpan.Zero ||
            !BizConnect.Time.VietnamTime.IsDayStart(start) || end - start != TimeSpan.FromDays(1) ||
            start > DateTimeOffset.UtcNow)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_PERIOD_ALIGNMENT"));
        }

        var metrics = await mediator.Send(new GetInsightSnapshotQuery(tenantId, start, end), context.CancellationToken);
        var response = new GetDailySnapshotsResponse();

        foreach (var m in metrics)
        {
            response.Metrics.Add(new OwnerMetricItem
            {
                Producer = m.Producer,
                Code = m.Code,
                TenantId = m.TenantId?.ToString("D") ?? string.Empty,
                DimensionType = m.DimensionType,
                DimensionId = m.DimensionId?.ToString("D") ?? string.Empty,
                DimensionLabel = m.DimensionLabel ?? string.Empty,
                Value = m.Value.ToString(CultureInfo.InvariantCulture),
                PeriodStart = m.PeriodStart.ToString("O"),
                PeriodEnd = m.PeriodEnd.ToString("O"),
                CapturedAt = m.CapturedAt.ToString("O")
            });
        }

        return response;
    }

    public override async Task<GetEvidencePageResponse> GetEvidencePage(GetEvidencePageRequest request, ServerCallContext context)
    {
        Guid? tenantId = string.IsNullOrWhiteSpace(request.TenantId) || request.TenantId == "PLATFORM"
            ? null
            : Guid.Parse(request.TenantId);

        // Only the administrative history has platform-scope rows (catalogue changes).
        if (!ValidateScope(context, tenantId) || tenantId == Guid.Empty || tenantId is null && request.Channel != "admin-history")
            throw new RpcException(new Status(StatusCode.PermissionDenied, "FORBIDDEN_SCOPE"));

        Guid? after = string.IsNullOrWhiteSpace(request.After) ? null : Guid.Parse(request.After);
        int size = request.HasSize ? request.Size : 100;

        if (size is < 1 or > 100 || !new[] { "connection-history", "meeting-history", "admin-history" }.Contains(request.Channel, StringComparer.Ordinal))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_CHANNEL_OR_SIZE"));
        }

        var page = await mediator.Send(new GetInsightEvidenceQuery(tenantId, request.Channel, after, size), context.CancellationToken);
        var response = new GetEvidencePageResponse
        {
            Next = page.Next?.ToString("D") ?? string.Empty
        };

        foreach (var item in page.Items)
        {
            response.Items.Add(new OwnerEvidenceItem
            {
                EventId = item.EventId.ToString("D"),
                Producer = item.Producer,
                EventType = item.EventType,
                PayloadVersion = item.PayloadVersion,
                TenantId = item.TenantId?.ToString("D") ?? string.Empty,
                Category = item.Category,
                Action = item.Action,
                ResourceType = item.ResourceType,
                ResourceId = item.ResourceId?.ToString("D") ?? string.Empty,
                Result = item.Result,
                ActorId = item.ActorId?.ToString("D") ?? string.Empty,
                CorrelationId = item.CorrelationId?.ToString("D") ?? string.Empty,
                OccurredAt = item.OccurredAt.ToString("O")
            });
        }

        return response;
    }
}
