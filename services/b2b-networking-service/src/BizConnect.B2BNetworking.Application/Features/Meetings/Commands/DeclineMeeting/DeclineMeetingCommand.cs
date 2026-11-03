using MediatR;
using System.Text.Json;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Commands.DeclineMeeting;

public sealed record DeclineMeetingCommand(Guid CompanyId, Guid MeetingId) : ICommand<MeetingView>;
