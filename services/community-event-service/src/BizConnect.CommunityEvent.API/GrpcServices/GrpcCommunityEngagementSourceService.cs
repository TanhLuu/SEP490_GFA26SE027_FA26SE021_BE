using System.Globalization;
using BizConnect.CommunityEvent.Application.Insights;
using BizConnect.Contracts.Community.V1;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace BizConnect.CommunityEvent.API.GrpcServices;

[Authorize(AuthenticationSchemes = "InsightsRead")]
public sealed class GrpcCommunityEngagementSourceService(ISender mediator) : CommunityEngagementSourceService.CommunityEngagementSourceServiceBase
{
    private static bool ValidateScope(ServerCallContext context, Guid? tenantId)
    {
        var user = context.GetHttpContext().User;
        var claimVal = user.FindFirst("insights.read.tenant")?.Value;
        var expectedVal = tenantId?.ToString("D") ?? "PLATFORM";
        return claimVal == expectedVal;
    }

    public override async Task<EngagementActivityResponse> GetEngagementActivity(GetEngagementActivityRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.TenantId, out var tenantId) || tenantId == Guid.Empty ||
            !Guid.TryParse(request.CompanyId, out var companyId) || companyId == Guid.Empty)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_TENANT_OR_COMPANY"));
        }

        if (!ValidateScope(context, tenantId))
        {
            throw new RpcException(new Status(StatusCode.PermissionDenied, "FORBIDDEN_SCOPE"));
        }

        if (!DateTimeOffset.TryParse(request.Start, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var start) ||
            !DateTimeOffset.TryParse(request.End, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var end))
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_DATETIME_FORMAT"));
        }

        if (start.Offset != TimeSpan.Zero || end.Offset != TimeSpan.Zero ||
            end - start != TimeSpan.FromDays(30) || end > DateTimeOffset.UtcNow)
        {
            throw new RpcException(new Status(StatusCode.InvalidArgument, "INVALID_ACTIVITY_WINDOW"));
        }

        var activity = await mediator.Send(new ReadEngagementActivity(tenantId, companyId, start, end), context.CancellationToken);

        return new EngagementActivityResponse
        {
            TenantId = activity.TenantId.ToString("D"),
            CompanyId = activity.CompanyId.ToString("D"),
            AttendedEvents = activity.AttendedEvents,
            RespondedSurveys = activity.RespondedSurveys,
            WindowStart = activity.WindowStart.ToString("O"),
            WindowEnd = activity.WindowEnd.ToString("O"),
            CapturedAt = activity.CapturedAt.ToString("O")
        };
    }
}
