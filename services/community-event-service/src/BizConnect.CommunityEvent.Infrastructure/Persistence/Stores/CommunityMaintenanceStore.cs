using Microsoft.EntityFrameworkCore;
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
using BizConnect.CommunityEvent.Application.Features.Maintenance;

namespace BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
public sealed class CommunityMaintenanceStore(CommunityEventDbContext db) : ICommunityMaintenanceStore
{
    public async Task<IReadOnlyList<CommunityObjectRef>> DueVotingAsync(DateTimeOffset now, CancellationToken ct) => await db.VotingSessions.AsNoTracking().Where(s => s.Status == VotingSessionStatus.OPEN && s.ClosesAt <= now).OrderBy(s => s.ClosesAt).Take(100).Select(s => new CommunityObjectRef(s.TenantId, s.VotingSessionId)).ToArrayAsync(ct);
    public async Task<IReadOnlyList<CommunityObjectRef>> DueEventsAsync(DateTimeOffset now, CancellationToken ct) => await db.Events.AsNoTracking().Where(e => e.Status == EventStatus.OPEN && (e.StartsAt <= now || e.RegistrationClosesAt <= now || (e.Capacity == null || db.EventRegistrations.Count(r => r.EventId == e.EventId && (r.Status == EventRegistrationStatus.CONFIRMED || r.Status == EventRegistrationStatus.PENDING_PAYMENT)) < e.Capacity) && db.EventRegistrations.Any(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.WAITLISTED)) || e.Status != EventStatus.CANCELLED && e.Status != EventStatus.COMPLETED && db.EventRegistrations.Any(r => r.EventId == e.EventId && r.Status == EventRegistrationStatus.PENDING_PAYMENT && (r.HoldExpiresAt ?? r.RegisteredAt.AddMinutes(15)) <= now)).OrderBy(e => e.UpdatedAt).Take(100).Select(e => new CommunityObjectRef(e.TenantId, e.EventId)).ToArrayAsync(ct);
    public Task<int> SetSurveyStatusesBeforeAsync(SurveyStatus expected, SurveyStatus target, DateTimeOffset cutoff, CancellationToken ct) => db.Surveys.Where(s => s.Status == expected && s.ClosesAt <= cutoff).ExecuteUpdateAsync(update => update.SetProperty(s => s.Status, target), ct);
}
