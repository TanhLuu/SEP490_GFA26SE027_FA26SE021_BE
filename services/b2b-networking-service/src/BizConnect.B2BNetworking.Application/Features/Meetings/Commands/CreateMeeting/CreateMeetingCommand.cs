using MediatR;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CreateMeeting;

public sealed record CreateMeetingCommand(Guid CompanyId, Guid ConnectionId, string Title, string? Description, string MeetingType,
    string? LocationText, string? MeetingUrl, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    IReadOnlyList<ParticipantIdentity>? InvitedParticipants, Guid? TenantId = null) : ICommand<MeetingView>;
