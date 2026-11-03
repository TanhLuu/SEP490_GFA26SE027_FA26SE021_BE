using MediatR;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.AddMeetingParticipant;

public sealed record AddMeetingParticipantCommand(Guid CompanyId, Guid MeetingId, Guid ParticipantCompanyId, Guid AccountId) : ICommand<MeetingView>;
