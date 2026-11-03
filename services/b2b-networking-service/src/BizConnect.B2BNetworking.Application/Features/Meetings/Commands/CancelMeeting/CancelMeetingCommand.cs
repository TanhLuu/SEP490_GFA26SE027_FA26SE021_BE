using MediatR;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.CancelMeeting;

public sealed record CancelMeetingCommand(Guid CompanyId, Guid MeetingId, long ExpectedVersion) : ICommand<MeetingView>;
