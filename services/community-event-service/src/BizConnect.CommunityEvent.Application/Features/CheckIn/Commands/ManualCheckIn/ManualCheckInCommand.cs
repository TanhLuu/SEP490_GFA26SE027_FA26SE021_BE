using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.ManualCheckIn;
public sealed record ManualCheckInCommand(Guid Tenant, Guid EventId, Guid Registration) : ICommand<CheckInReceipt>, IAllowedWhileSuspended;
