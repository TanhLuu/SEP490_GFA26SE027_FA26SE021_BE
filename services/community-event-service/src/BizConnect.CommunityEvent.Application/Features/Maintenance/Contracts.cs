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
/// <summary>An event, voting session or survey due for its one-day reminder. <paramref name="At"/> is the event start or the close.</summary>
public sealed record CommunityReminder(string ObjectType, Guid TenantId, Guid Id, string Title, DateTimeOffset At, string? Place = null);
public interface ICommunityMaintenanceStore
{
    Task<IReadOnlyList<CommunityObjectRef>> DueVotingAsync(DateTimeOffset now, CancellationToken ct);
    /// <summary>Open sessions whose start time has come, whether or not voters can vote yet.</summary>
    Task<IReadOnlyList<CommunityObjectRef>> StartedVotingAsync(DateTimeOffset now, CancellationToken ct);
    /// <summary>Paid events awaiting the association's confirmation are left out: only the association moves them.</summary>
    Task<IReadOnlyList<CommunityObjectRef>> DueEventsAsync(DateTimeOffset now, CancellationToken ct);
    Task<int> SetSurveyStatusesBeforeAsync(SurveyStatus expected, SurveyStatus target, DateTimeOffset cutoff, CancellationToken ct);
    Task<IReadOnlyList<CommunityReminder>> DueRemindersAsync(DateTimeOffset now, CancellationToken ct);
    /// <summary>Accounts holding a seat (confirmed or awaiting payment) at the event.</summary>
    Task<Guid[]> EventRegistrantAccountsAsync(Guid eventId, CancellationToken ct);
    /// <summary>Marks the reminder sent and stores its notice together; false when another sweep already sent it.</summary>
    Task<bool> RecordReminderAsync(CommunityReminder reminder, OutboxMessage? notice, DateTimeOffset now, CancellationToken ct);
}

public interface ICommunityMaintenanceRunner
{
    Task RunEventAsync(Guid tenant, Guid id, DateTimeOffset now, CancellationToken ct);
}
