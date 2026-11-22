using MediatR;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.RescheduleMeeting;

public sealed record RescheduleMeetingCommand(Guid CompanyId, Guid MeetingId, long ExpectedVersion, DateTimeOffset StartsAt, DateTimeOffset EndsAt) : ICommand<MeetingView>;
