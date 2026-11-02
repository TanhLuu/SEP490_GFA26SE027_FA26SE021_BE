using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Queries.ResolveEventParticipant;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Application.Features.Voting.Queries.ResolveVotingMembership;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Enums;

namespace BizConnect.CommunityEvent.UnitTests;
// Compatibility exists only in tests. No business workflow is reimplemented here.
internal sealed class EventAccess(ICurrentActor actor, ICommunityAccessAuthorizer authorizer, IEventParticipantBoundary boundary)
{
    public void Manage(Guid tenant, bool read = false) => EventAccessRules.Manage(authorizer, tenant, read);
    public bool CanReadManagement(Guid tenant) => EventAccessRules.CanReadManagement(authorizer, tenant);
    public Task<EventParticipantContext> ResolveAsync(Guid tenant, CancellationToken ct) => new ResolveEventParticipantQueryHandler(actor, boundary).Handle(new(tenant), ct);
    public static void EnsureEligible(Event e, EventParticipantContext context) => EventAccessRules.EnsureEligible(e, context);
}

internal sealed class CheckInAccess(ICurrentActor actor, ICommunityAccessAuthorizer authorizer)
{
    public void Staff(Guid tenant, bool read = false) => CheckInRules.Staff(authorizer, tenant, read);
    public void Participant(Guid tenant) => CheckInRules.Participant(actor, tenant);
    public void Own(EventRegistration r) => CheckInRules.Own(actor, r);
}

internal sealed class SurveyAccess(ICurrentActor actor)
{
    public void EnsureParticipant(Guid tenant) => SurveyWorkflowRules.EnsureParticipant(actor, tenant);
}

internal sealed class VotingAccess(ICurrentActor actor, IVotingFeatureGate feature, IVotingMembershipResolver membership)
{
    public Task<Guid> ParticipantAsync(Guid tenant, CancellationToken ct, bool historicalRead = false) => new ResolveVotingMembershipQueryHandler(actor, feature, membership).Handle(new(tenant, historicalRead), ct);
}

internal sealed class AttendanceRecorder(ICheckInStore store)
{
    public Task<CheckInReceipt> RecordAsync(Event e, EventRegistration r, AttendanceMethod method, Guid? staff, DateTimeOffset at, CancellationToken ct) => new RecordAttendanceCommandHandler(store).Handle(new(e, r, method, staff, at), ct);
}
