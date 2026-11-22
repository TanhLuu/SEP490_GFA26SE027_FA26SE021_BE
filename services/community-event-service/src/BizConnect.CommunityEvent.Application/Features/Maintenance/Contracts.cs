using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using MediatR;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Announcements;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentVerified;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.HandleEventFeePaymentFailed;

namespace BizConnect.CommunityEvent.Application.Features.Maintenance;
public sealed record CommunityObjectRef(Guid TenantId, Guid Id);
public interface ICommunityMaintenanceStore
{
    Task<IReadOnlyList<CommunityObjectRef>> DueVotingAsync(DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<CommunityObjectRef>> DueEventsAsync(DateTimeOffset now, CancellationToken ct);
    Task<int> SetSurveyStatusesBeforeAsync(SurveyStatus expected, SurveyStatus target, DateTimeOffset cutoff, CancellationToken ct);
}

public interface ICommunityMaintenanceRunner
{
    Task RunEventAsync(Guid tenant, Guid id, DateTimeOffset now, CancellationToken ct);
}
